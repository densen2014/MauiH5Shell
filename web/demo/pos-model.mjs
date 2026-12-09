export function makeProduct(code, name, price) {
  code = code.trim();
  name = name.trim();
  if (!code || code.length > 120 || !name || name.length > 40 ||
      /[^\x20-\x7e]/.test(code + name) || !/^\d{1,6}(?:\.\d{1,2})?$/.test(price)) {
    throw new RangeError("Invalid product.");
  }
  const [whole, fraction = ""] = price.split(".");
  return { code, name, cents: Number(whole) * 100 + Number(fraction.padEnd(2, "0")) };
}

export function addProduct(cart, product) {
  const existing = cart.find(item => item.code === product.code);
  const updated = existing
    ? cart.map(item => item.code === product.code ? { ...item, quantity: item.quantity + 1 } : item)
    : [...cart, { ...product, quantity: 1 }];
  if (updated.some(item => item.quantity > 999) ||
      updated.reduce((sum, item) => sum + item.cents * item.quantity, 0) > 999999999) {
    throw new RangeError("Sale exceeds the demo limit.");
  }
  return updated;
}

export function formatMoney(cents) {
  return (cents / 100).toFixed(2);
}

export function validateState(data) {
  if (!data || typeof data !== "object" || Array.isArray(data) ||
      !Array.isArray(data.products) || !Array.isArray(data.cart) ||
      typeof data.receipt !== "string" || data.receipt.length > 4096 ||
      (data.receiptCode !== undefined && !/^DEMO-\d+$/.test(data.receiptCode))) {
    throw new RangeError("Invalid saved sale data.");
  }
  const validateProduct = item => {
    if (!item || typeof item !== "object" || typeof item.code !== "string" ||
        typeof item.name !== "string" || !Number.isSafeInteger(item.cents) ||
        item.cents < 0 || item.cents > 99999999) {
      throw new RangeError("Invalid saved product.");
    }
    const product = makeProduct(item.code, item.name, formatMoney(item.cents));
    if (product.code !== item.code || product.name !== item.name || product.cents !== item.cents) {
      throw new RangeError("Invalid saved product.");
    }
  };
  for (const list of [data.products, data.cart]) {
    const codes = new Set();
    for (const item of list) {
      validateProduct(item);
      if (codes.has(item.code)) {
        throw new RangeError("Duplicate saved product.");
      }
      codes.add(item.code);
    }
  }
  if (data.cart.some(item => !Number.isInteger(item.quantity) || item.quantity < 1 || item.quantity > 999) ||
      data.cart.reduce((sum, item) => sum + item.cents * item.quantity, 0) > 999999999) {
    throw new RangeError("Invalid saved cart.");
  }
  if (/[^\x20-\x7e\n]/.test(data.receipt)) {
    throw new RangeError("Invalid saved receipt.");
  }
  return data;
}

export function makeReceipt(cart, receiptCode) {
  if (!cart.length || !/^DEMO-\d+$/.test(receiptCode)) {
    throw new RangeError("Invalid sale.");
  }
  const total = cart.reduce((sum, item) => sum + item.cents * item.quantity, 0);
  const text = ["DEMO SALE", receiptCode,
    ...cart.map(item => `${item.name} x${item.quantity} ${formatMoney(item.cents * item.quantity)}`),
    `TOTAL ${formatMoney(total)}`, "NO PAYMENT PROCESSED"].join("\n");
  const job = { text, barcode: receiptCode, qr: receiptCode, cut: true };
  const payload = JSON.stringify(job);
  const query = new URLSearchParams({ format: "structured-v1", requestId: "0".repeat(32), session: "0".repeat(32) });
  if (payload.length > 4096 || `printble://${encodeURIComponent(payload)}?${query}`.length > 8192) {
    throw new RangeError("Receipt exceeds the demo limit.");
  }
  return job;
}
