import { ShellClient } from "../shell-sdk/shell-sdk.mjs";
import { makeProduct, addProduct, formatMoney as money, makeReceipt, validateState } from "./pos-model.mjs";

const zh = {
  title:"销售演示", notice:"仅供演示，不处理支付。", products:"商品管理", code:"条码（可打印 ASCII）", name:"品名（可打印 ASCII）", price:"价格", save:"保存商品",
  sale:"销售", scanCode:"扫码或输入条码", add:"加入购物车", scan:"扫码", checkout:"完成演示销售", receipt:"最近小票", transport:"打印连接",
  printReceipt:"打印小票", remove:"删除", label:"打印标签", total:"合计", missing:"没有找到商品。", invalid:"请输入有效条码、ASCII 品名和价格。",
  empty:"购物车为空。", confirm:"完成本次演示销售？不会处理支付。", saved:"销售已完成；可单独打印小票。", unavailable:"原生打印或扫码不可用。",
  sent:"数据已发送，请检查打印机。", storage:"本地存储不可用，数据未保存。", quantity:"数量", network:"网络", bluetooth:"蓝牙",
  cartLimit:"数量、金额或小票长度超过演示范围。", edit:"编辑", cancelEdit:"取消编辑", duplicate:"该条码已存在，请使用编辑修改。",
  snapshot:"购物车保留加入时的名称和价格；商品变价后可删除并重新加入。"
};
const en = {
  title:"Sales demo", notice:"Demo only. No payment is processed.", products:"Products", code:"Barcode (printable ASCII)", name:"Name (printable ASCII)", price:"Price", save:"Save product",
  sale:"Sale", scanCode:"Scan or enter barcode", add:"Add to sale", scan:"Scan", checkout:"Complete demo sale", receipt:"Last receipt", transport:"Printer connection",
  printReceipt:"Print receipt", remove:"Delete", label:"Print label", total:"Total", missing:"Product not found.", invalid:"Enter a valid barcode, ASCII name and price.",
  empty:"The cart is empty.", confirm:"Complete this demo sale? No payment will be processed.", saved:"Sale completed; the receipt can be printed separately.", unavailable:"Native printing or scanning is unavailable.",
  sent:"Data sent. Check the printer.", storage:"Local storage is unavailable; data was not saved.", quantity:"Quantity", network:"Network", bluetooth:"Bluetooth",
  cartLimit:"Quantity, amount or receipt length exceeds the demo limit.", edit:"Edit", cancelEdit:"Cancel edit", duplicate:"This barcode already exists; use Edit to change it.",
  snapshot:"The cart retains the name and price from when an item was added. Remove and add it again to use a new price."
};
const es = {
  title:"Venta de demostración", notice:"Solo demostración. No se procesa ningún pago.", products:"Productos", code:"Código (ASCII imprimible)", name:"Nombre (ASCII imprimible)", price:"Precio", save:"Guardar producto",
  sale:"Venta", scanCode:"Escanee o introduzca el código", add:"Añadir a la venta", scan:"Escanear", checkout:"Completar venta de prueba", receipt:"Último recibo", transport:"Conexión de impresora",
  printReceipt:"Imprimir recibo", remove:"Eliminar", label:"Imprimir etiqueta", total:"Total", missing:"Producto no encontrado.", invalid:"Introduzca código, nombre ASCII y precio válidos.",
  empty:"El carrito está vacío.", confirm:"¿Completar esta venta de prueba? No se procesará ningún pago.", saved:"Venta completada; puede imprimir el recibo por separado.", unavailable:"La impresión o el escaneo nativos no están disponibles.",
  sent:"Datos enviados. Compruebe la impresora.", storage:"El almacenamiento local no está disponible; no se guardaron los datos.", quantity:"Cantidad", network:"Red", bluetooth:"Bluetooth",
  cartLimit:"La cantidad, el importe o el recibo excede el límite de la demostración.", edit:"Editar", cancelEdit:"Cancelar edición", duplicate:"El código ya existe; use Editar para cambiarlo.",
  snapshot:"El carrito conserva el nombre y el precio al añadir el producto. Elimínelo y añádalo de nuevo para usar el precio nuevo."
};
const language = navigator.language.toLowerCase();
const t = language.startsWith("zh") ? zh : language.startsWith("es") ? es : en;
document.documentElement.lang = language.startsWith("zh") ? "zh" : language.startsWith("es") ? "es" : "en";
document.title = t.title;
document.querySelectorAll("[data-i18n]").forEach(element => { element.textContent = t[element.dataset.i18n]; });
const $ = id => document.getElementById(id);
for (const select of [$("transport"), $("label-transport")]) {
  select.options[0].textContent = t.network;
  select.options[1].textContent = t.bluetooth;
}
const tabs = [...document.querySelectorAll('[role="tab"]')];
document.querySelector('[role="tablist"]').setAttribute("aria-label", t.title);
function selectTab(selected, focus = false) {
  for (const tab of tabs) {
    const active = tab === selected;
    tab.setAttribute("aria-selected", String(active));
    tab.tabIndex = active ? 0 : -1;
    $(tab.getAttribute("aria-controls")).hidden = !active;
  }
  if (focus) selected.focus();
}
for (const tab of tabs) {
  tab.addEventListener("click", () => selectTab(tab));
  tab.addEventListener("keydown", event => {
    const index = tabs.indexOf(tab);
    let target;
    if (event.key === "ArrowRight") target = tabs[(index + 1) % tabs.length];
    else if (event.key === "ArrowLeft") target = tabs[(index + tabs.length - 1) % tabs.length];
    else if (event.key === "Home") target = tabs[0];
    else if (event.key === "End") target = tabs[tabs.length - 1];
    if (target) {
      event.preventDefault();
      selectTab(target, true);
    }
  });
}
const storageKey = "mauih5shell-pos-demo-v1";
let state = { products: [], cart: [], receipt: "" };
let client;
let features = [];
let busy = false;
let editingCode = null;
let storageAvailable = true;
try {
  const saved = localStorage.getItem(storageKey);
  if (saved) {
    state = validateState(JSON.parse(saved));
  }
} catch (error) {
  storageAvailable = false;
  $("status").textContent = `${t.storage} ${error.message}`;
}

function save(next) {
  if (!storageAvailable) {
    $("status").textContent = t.storage;
    return false;
  }
  try {
    localStorage.setItem(storageKey, JSON.stringify(next));
    state = next;
    render();
    return true;
  } catch (error) {
    $("status").textContent = `${t.storage} ${error.message}`;
    return false;
  }
}
function button(text, action) {
  const element = document.createElement("button");
  element.type = "button";
  element.textContent = text;
  element.onclick = action;
  return element;
}
function updateButtons() {
  $("scan").disabled = busy || !features.includes("scan");
  const canPrint = features.includes("structuredprint") && features.includes($("transport").value);
  $("print-receipt").disabled = busy || !state.receipt || !canPrint;
  document.querySelectorAll("[data-print-label]").forEach(element => { element.disabled = busy || !canPrint; });
}
function cancelEdit() {
  editingCode = null;
  $("product-form").reset();
  $("code").readOnly = false;
  $("cancel-edit").hidden = true;
}
$("cancel-edit").onclick = cancelEdit;
function render() {
  $("products").replaceChildren();
  for (const product of state.products) {
    const row = document.createElement("div");
    const description = document.createElement("span");
    description.textContent = `${product.code} — ${product.name} — ${money(product.cents)}`;
    const print = button(t.label, () => printJob({ text: `${product.name}\n${money(product.cents)}\n${product.code}`, barcode: product.code, qr: product.code, cut: true }));
    print.dataset.printLabel = "";
    const edit = button(t.edit, () => {
      editingCode = product.code;
      $("code").value = product.code;
      $("code").readOnly = true;
      $("name").value = product.name;
      $("price").value = money(product.cents);
      $("cancel-edit").hidden = false;
      $("name").focus();
    });
    row.append(description, edit, print, button(t.remove, () => {
      if (save({ ...state, products: state.products.filter(item => item.code !== product.code) }) && editingCode === product.code) cancelEdit();
    }));
    $("products").append(row);
  }
  $("cart").replaceChildren();
  let total = 0;
  for (const item of state.cart) {
    total += item.cents * item.quantity;
    const row = document.createElement("div");
    const description = document.createElement("span");
    description.textContent = `${item.name} × ${item.quantity} = ${money(item.cents * item.quantity)}`;
    row.append(description, button(t.remove, () => save({ ...state, cart: state.cart.filter(entry => entry.code !== item.code) })));
    $("cart").append(row);
  }
  $("total").textContent = `${t.total}: ${money(total)}`;
  $("receipt").textContent = state.receipt;
  updateButtons();
}
$("product-form").onsubmit = event => {
  event.preventDefault();
  let product;
  try {
    product = makeProduct($("code").value, $("name").value, $("price").value);
  } catch (error) {
    if (!(error instanceof RangeError)) throw error;
    $("status").textContent = t.invalid;
    return;
  }
  if (editingCode === null && state.products.some(item => item.code === product.code)) {
    $("status").textContent = t.duplicate;
    return;
  }
  if (save({ ...state, products: [...state.products.filter(item => item.code !== product.code), product] })) {
    cancelEdit();
    $("status").textContent = "";
  }
};
function addCode(code) {
  const product = state.products.find(item => item.code === code.trim());
  if (!product) { $("status").textContent = t.missing; return; }
  let cart;
  try {
    cart = addProduct(state.cart, product);
  } catch (error) {
    if (!(error instanceof RangeError)) throw error;
    $("status").textContent = t.cartLimit;
    return;
  }
  if (save({ ...state, cart })) { $("sale-code").value = ""; $("status").textContent = ""; }
}
$("add").onclick = () => addCode($("sale-code").value);
$("sale-code").addEventListener("keydown", event => { if (event.key === "Enter") { event.preventDefault(); addCode(event.target.value); } });
$("checkout").onclick = () => {
  if (!state.cart.length) { $("status").textContent = t.empty; return; }
  const receiptCode = `DEMO-${Date.now()}`;
  let job;
  try {
    job = makeReceipt(state.cart, receiptCode);
  } catch (error) {
    if (!(error instanceof RangeError)) throw error;
    $("status").textContent = t.cartLimit;
    return;
  }
  if (!confirm(t.confirm)) return;
  if (save({ ...state, cart: [], receipt: job.text, receiptCode })) {
    $("status").textContent = t.saved;
    selectTab($("tab-receipt"), true);
  }
};
async function printJob(job) {
  const protocol = $("transport").value;
  if (!client || !features.includes("structuredprint") || !features.includes(protocol)) { $("status").textContent = t.unavailable; return; }
  busy = true;
  updateButtons();
  try {
    await client.call(protocol, { payload: JSON.stringify(job), parameters: { format: "structured-v1" }, timeoutMs: 120000 });
    $("status").textContent = t.sent;
  } catch (error) { $("status").textContent = error.message; }
  finally { busy = false; updateButtons(); }
}
for (const select of [$("transport"), $("label-transport")]) {
  select.onchange = () => {
    $("transport").value = select.value;
    $("label-transport").value = select.value;
    updateButtons();
  };
}
$("print-receipt").onclick = () => printJob({ text: state.receipt, ...(state.receiptCode ? { barcode: state.receiptCode, qr: state.receiptCode } : {}), cut: true });
$("scan").onclick = async () => {
  busy = true; updateButtons();
  try { const result = await client.call("scan", { timeoutMs: 120000 }); addCode(result.value); }
  catch (error) { $("status").textContent = error.message; }
  finally { busy = false; updateButtons(); }
};
async function initialize() {
  client = new ShellClient();
  try { features = (await client.call("getapis")).features; }
  catch (error) {
    if (storageAvailable) $("status").textContent = error.code === "unavailable" ? t.unavailable : error.message;
  }
  updateButtons();
}
window.addEventListener("pagehide", () => { client?.dispose(); client = null; features = []; });
window.addEventListener("pageshow", event => { if (event.persisted) initialize(); });
render();
initialize();
