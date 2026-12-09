import test from "node:test";
import assert from "node:assert/strict";
import { makeProduct, addProduct, makeReceipt, validateState } from "./pos-model.mjs";

test("validates products and parses cents without floating point rounding", () => {
  assert.deepEqual(makeProduct(" A ", " ITEM ", "1.01"), { code: "A", name: "ITEM", cents: 101 });
  assert.equal(makeProduct("A", "B", "0.1").cents, 10);
  for (const price of ["-1", "1.001", "1000000", "1e2", ""]) {
    assert.throws(() => makeProduct("A", "B", price), RangeError);
  }
  assert.throws(() => makeProduct("A", "中文", "1"), RangeError);
  assert.throws(() => makeProduct("x".repeat(121), "B", "1"), RangeError);
});

test("keeps the original cart snapshot and enforces limits without mutation", () => {
  const first = addProduct([], makeProduct("A", "OLD", "2.50"));
  const second = addProduct(first, makeProduct("A", "NEW", "3.50"));
  assert.deepEqual(second, [{ code: "A", name: "OLD", cents: 250, quantity: 2 }]);
  assert.equal(first[0].quantity, 1);
  assert.throws(() => addProduct([{ ...first[0], quantity: 999 }], first[0]), RangeError);
  assert.throws(() => addProduct([], { code: "A", name: "B", cents: 1000000000 }), RangeError);
});

test("builds a bounded printable demo receipt", () => {
  const cart = addProduct([], makeProduct("A", "APPLE", "2.50"));
  const job = makeReceipt(addProduct(cart, cart[0]), "DEMO-123");
  assert.equal(job.text, "DEMO SALE\nDEMO-123\nAPPLE x2 5.00\nTOTAL 5.00\nNO PAYMENT PROCESSED");
  assert.equal(job.barcode, "DEMO-123");
  assert.equal(job.qr, "DEMO-123");
  assert.equal(job.cut, true);
  assert.throws(() => makeReceipt([], "DEMO-123"), RangeError);
  assert.throws(() => makeReceipt(cart, "invalid"), RangeError);
  assert.throws(() => makeReceipt(Array.from({ length: 300 }, (_, i) => ({ code: `${i}`, name: "A".repeat(40), cents: 1, quantity: 1 })), "DEMO-123"), RangeError);
});

test("validates stored snapshots before they can be used or overwritten", () => {
  const product = makeProduct("A", "APPLE", "2.50");
  const state = { products: [product], cart: [{ ...product, quantity: 2 }], receipt: "DEMO SALE", receiptCode: "DEMO-123" };
  assert.equal(validateState(state), state);
  for (const invalid of [
    { ...state, products: [product, product] },
    { ...state, cart: [{ ...product, quantity: -1 }] },
    { ...state, cart: [{ ...product, cents: 1.5, quantity: 1 }] },
    { ...state, receipt: "bad\u001b" },
    { ...state, receiptCode: "bad" },
    { ...state, products: [null] }
  ]) {
    assert.throws(() => validateState(invalid), RangeError);
  }
});
