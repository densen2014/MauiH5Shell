import test from "node:test";
import assert from "node:assert/strict";
import { readFile, readdir } from "node:fs/promises";
import { runInNewContext } from "node:vm";
import { ShellClient } from "./shell-sdk.mjs";

class FakeChannel {
  listeners = new Set();
  messages = [];
  addEventListener(_, listener) { this.listeners.add(listener); }
  removeEventListener(_, listener) { this.listeners.delete(listener); }
  postMessage(message) { this.messages.push(message); }
  respond(data) { for (const listener of this.listeners) listener({ data }); }
}

test("demo index links every demo page and pages share the theme", async () => {
  const demo = new URL("../demo/", import.meta.url);
  const index = await readFile(new URL("index.html", demo), "utf8");
  const pages = (await readdir(demo)).filter(name => name.endsWith(".html") && name !== "index.html");
  assert.ok(pages.length > 0);
  for (const page of pages) {
    assert.ok(index.includes(`"${page}"`), `${page} missing from demo index`);
    const html = await readFile(new URL(page, demo), "utf8");
    assert.ok(html.includes('href="demo.css"'), `${page} missing shared styles`);
    assert.ok(html.includes('src="demo-theme.mjs"'), `${page} missing shared theme`);
    if (page === "pos.html") {
      assert.ok(html.includes('src="pos.mjs"'), `${page} missing sales module`);
      assert.ok((await readFile(new URL("pos.mjs", demo), "utf8")).includes("../shell-sdk/shell-sdk.mjs"));
    } else {
      assert.ok(html.includes("../shell-sdk/shell-sdk.mjs"), `${page} missing SDK`);
    }
  }
});

test("demo theme syncs native theme and reconnects after page restoration", async () => {
  const html = await readFile(new URL("../demo/index.html", import.meta.url), "utf8");
  const script = html.match(/<script type="module">([\s\S]*?)<\/script>/)[1]
    .replace('import { ShellClient } from "../shell-sdk/shell-sdk.mjs";', "");
  const elements = new Map();
  const element = () => ({ textContent: "", dataset: {}, addEventListener(name, handler) { this[name] = handler; },
    setAttribute() {}, append() {} });
  const root = element();
  const events = {};
  const calls = [];
  const clients = [];
  class Client {
    constructor() { clients.push(this); }
    async call(protocol, options) {
      calls.push([protocol, options?.parameters?.mode]);
      return protocol === "getapis" ? { features: ["theme"] } : "ok";
    }
    dispose() { this.disposed = true; }
  }
  runInNewContext(script, {
    ShellClient: Client, navigator: { language: "en" },
    document: { documentElement: root, getElementById(id) { if (!elements.has(id)) elements.set(id, element()); return elements.get(id); }, createElement: element },
    localStorage: { getItem() { return "dark"; }, setItem() {} },
    window: { addEventListener(name, handler) { events[name] = handler; } }
  });
  await new Promise(resolve => setImmediate(resolve));
  assert.deepEqual(calls, [["getapis", undefined], ["theme", "dark"]]);
  elements.get("theme").click();
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(root.dataset.theme, "light");
  assert.deepEqual(calls[2], ["theme", "light"]);
  events.pagehide();
  assert.equal(clients[0].disposed, true);
  events.pageshow({ persisted: true });
  await new Promise(resolve => setImmediate(resolve));
  assert.deepEqual(calls.slice(3), [["getapis", undefined], ["theme", "light"]]);
});

test("packaged demo entry navigates to the demo directory before resolving links", async () => {
  const entry = await readFile(new URL("../../src/MauiH5Shell.App/Resources/Raw/wwwroot/index.html", import.meta.url), "utf8");
  assert.match(entry, /http-equiv="refresh" content="0; url=demo\/index\.html"/);
  const index = new URL("demo/index.html", "https://local.example/");
  assert.equal(new URL("pos.html", index).pathname, "/demo/pos.html");
  assert.equal(new URL("../shell-sdk/shell-sdk.mjs", new URL("pos.html", index)).pathname, "/shell-sdk/shell-sdk.mjs");
});

test("packaged pages use only their explicitly injected native bridge", async () => {
  const previousWindow = globalThis.window;
  const channel = new FakeChannel();
  try {
    for (const protocol of ["https:", "app:"]) {
      globalThis.window = { location: { hostname: "0.0.0.1", protocol }, chrome: { webview: channel } };
      const client = new ShellClient();
      await assert.rejects(client.call("getapis"), error => error.code === "unavailable");
      client.dispose();
    }
    assert.deepEqual(channel.messages, []);
    const localChannel = new FakeChannel();
    globalThis.window = { location: { hostname: "0.0.0.1", protocol: "https:" }, chrome: { webview: channel }, MauiH5Shell: localChannel, dispatchEvent() {} };
    const localClient = new ShellClient({ createId: () => "local" });
    const localRequest = localClient.call("getapis");
    assert.equal(localChannel.messages[0], "getapis://?requestId=local");
    localChannel.respond({ protocol: "getapis", requestId: "local", ok: true, data: {}, error: null });
    await localRequest;
    localClient.dispose();
    assert.deepEqual(channel.messages, []);
    globalThis.window = { location: { hostname: "factory.example", protocol: "https:" }, chrome: { webview: channel }, dispatchEvent() {} };
    const client = new ShellClient({ createId: () => "remote" });
    const request = client.call("getapis");
    assert.equal(channel.messages[0], "getapis://?requestId=remote");
    channel.respond({ protocol: "getapis", requestId: "remote", ok: true, data: {}, error: null });
    await request;
    client.dispose();
  } finally {
    if (previousWindow === undefined) delete globalThis.window;
    else globalThis.window = previousWindow;
  }
});

test("supports cryptographic IDs when randomUUID is unavailable", async () => {
  const descriptor = Object.getOwnPropertyDescriptor(globalThis, "crypto");
  Object.defineProperty(globalThis, "crypto", {
    configurable: true,
    value: { getRandomValues(bytes) { bytes.fill(42); return bytes; } }
  });
  try {
    const channel = new FakeChannel();
    const client = new ShellClient({ channel });
    const pending = client.call("scan");
    const request = new URL(channel.messages[0]);
    assert.match(request.searchParams.get("requestId"), /^[a-f0-9]{32}$/);
    assert.match(request.searchParams.get("session"), /^[a-f0-9]{32}$/);
    channel.respond({ protocol: "scan", requestId: request.searchParams.get("requestId"),
      session: request.searchParams.get("session"), ok: true, data: "ok", error: null });
    assert.equal(await pending, "ok");
    client.dispose();
  } finally {
    if (descriptor) Object.defineProperty(globalThis, "crypto", descriptor);
    else delete globalThis.crypto;
  }
});

test("dispatches the neutral native result event", async () => {
  const previousWindow = globalThis.window;
  const previousCustomEvent = globalThis.CustomEvent;
  const events = [];
  globalThis.window = { dispatchEvent: event => events.push(event) };
  globalThis.CustomEvent = class { constructor(type, options) { this.type = type; this.detail = options.detail; } };
  try {
    const channel = new FakeChannel();
    const client = new ShellClient({ channel, createId: () => "event" });
    const pending = client.call("deviceinfo");
    channel.respond({ protocol: "deviceinfo", requestId: "event", ok: true, data: { platform: "Android" }, error: null });
    await pending;
    assert.equal(events.length, 1);
    assert.equal(events[0].type, "mauih5shell:native-result");
    assert.equal(events[0].detail.requestId, "event");
    client.dispose();
  } finally {
    if (previousWindow === undefined) delete globalThis.window;
    else globalThis.window = previousWindow;
    if (previousCustomEvent === undefined) delete globalThis.CustomEvent;
    else globalThis.CustomEvent = previousCustomEvent;
  }
});

test("sends theme commands and reports native validation errors", async () => {
  const channel = new FakeChannel();
  let id = 0;
  const client = new ShellClient({ channel, createId: () => String(++id) });
  const dark = client.call("theme", { parameters: { mode: "dark" } });
  assert.equal(channel.messages[0], "theme://?mode=dark&requestId=1");
  channel.respond({ protocol: "theme", requestId: "1", ok: true, data: "ok", error: null });
  assert.equal(await dark, "ok");
  const invalid = client.call("theme", { parameters: { mode: "invalid" } });
  channel.respond({ protocol: "theme", requestId: "2", ok: false, data: null, error: "Invalid theme request." });
  await assert.rejects(invalid, error => error.code === "native_error" && error.message === "Invalid theme request.");
  client.dispose();
});

test("transmits a structured receipt without converting it to raw printer commands", async () => {
  const channel = new FakeChannel();
  const client = new ShellClient({ channel, createId: () => "receipt" });
  const job = { text: "SALE\nTOTAL 5.00", barcode: "A{B", qr: "ORDER", cut: true };
  const pending = client.call("print", { payload: JSON.stringify(job), parameters: { format: "structured-v1" } });
  const message = channel.messages[0];
  const queryStart = message.indexOf("?");
  assert.deepEqual(JSON.parse(decodeURIComponent(message.slice("print://".length, queryStart))), job);
  const query = new URLSearchParams(message.slice(queryStart + 1));
  assert.equal(query.get("format"), "structured-v1");
  channel.respond({ protocol: "print", requestId: "receipt", session: query.get("session"), ok: true, data: { sent: true }, error: null });
  assert.deepEqual(await pending, { sent: true });
  client.dispose();
});

test("matches concurrent out-of-order results and ignores duplicates", async () => {
  const channel = new FakeChannel();
  let id = 0;
  const client = new ShellClient({ channel, createId: () => String(++id) });
  const first = client.call("deviceinfo");
  const second = client.call("getapis");
  assert.equal(channel.messages[0], "deviceinfo://?requestId=1");
  channel.respond({ protocol: "deviceinfo", requestId: "2", ok: true, data: "wrong", error: null });
  channel.respond({ protocol: "getapis", requestId: "2", ok: true, data: 2, error: null });
  channel.respond({ protocol: "deviceinfo", requestId: "1", ok: true, data: 1, error: null });
  channel.respond({ protocol: "deviceinfo", requestId: "1", ok: true, data: 3, error: null });
  assert.deepEqual(await Promise.all([first, second]), [1, 2]);
  client.dispose();
});

test("accepts Android JSON replies and ignores malformed data", async () => {
  const channel = new FakeChannel();
  const client = new ShellClient({ channel, createId: () => "android" });
  const pending = client.call("deviceinfo");
  channel.respond("{invalid");
  channel.respond(JSON.stringify({ protocol: "deviceinfo", requestId: "android", ok: true, data: { platform: "Android" }, error: null }));
  assert.deepEqual(await pending, { platform: "Android" });
  client.dispose();
});

test("selects the Android channel when WebView2 is unavailable", async () => {
  const previousWindow = globalThis.window;
  const channel = new FakeChannel();
  globalThis.window = { MauiH5Shell: channel, dispatchEvent() {} };
  try {
    const client = new ShellClient({ createId: () => "android" });
    const pending = client.call("getapis");
    assert.equal(channel.messages[0], "getapis://?requestId=android");
    channel.respond(JSON.stringify({ protocol: "getapis", requestId: "android", ok: true, data: {}, error: null }));
    await pending;
    client.dispose();
  } finally {
    if (previousWindow === undefined) {
      delete globalThis.window;
    } else {
      globalThis.window = previousWindow;
    }
  }
});

test("supports Apple promise replies and transport errors", async () => {
  const previousWindow = globalThis.window;
  const channel = {
    postMessage(request) {
      if (request.startsWith("getapis")) {
        return Promise.resolve(JSON.stringify({ protocol: "getapis", requestId: "apple", ok: true, data: { platform: "iOS" }, error: null }));
      }
      return Promise.reject(new Error("not allowed"));
    }
  };
  globalThis.window = { webkit: { messageHandlers: { MauiH5Shell: channel } }, dispatchEvent() {} };
  try {
    const client = new ShellClient({ createId: () => "apple" });
    assert.deepEqual(await client.call("getapis"), { platform: "iOS" });
    await assert.rejects(client.call("deviceinfo"), { code: "transport_error" });
    client.dispose();
  } finally {
    if (previousWindow === undefined) {
      delete globalThis.window;
    } else {
      globalThis.window = previousWindow;
    }
  }
});

test("ignores stale Apple replies after request ID reuse", async () => {
  const replies = [];
  const channel = { postMessage() { return new Promise((resolve, reject) => replies.push({ resolve, reject })); } };
  const client = new ShellClient({ channel, createId: () => "same", timeoutMs: 15 });
  await assert.rejects(client.call("getapis"), { code: "timeout" });
  const next = client.call("getapis", { timeoutMs: 1000 });
  replies[0].reject(new Error("old failure"));
  await Promise.resolve();
  replies[1].resolve(JSON.stringify({ protocol: "getapis", requestId: "same", ok: true, data: "new", error: null }));
  assert.equal(await next, "new");
  client.dispose();
});

test("Apple reply cannot resolve a different pending ID", async () => {
  const replies = [];
  const channel = { postMessage() { return new Promise(resolve => replies.push(resolve)); } };
  let id = 0;
  const client = new ShellClient({ channel, createId: () => String(++id), timeoutMs: 1000 });
  const first = client.call("getapis");
  const second = client.call("getapis");
  replies[0](JSON.stringify({ protocol: "getapis", requestId: "2", ok: true, data: "wrong", error: null }));
  await Promise.resolve();
  replies[1](JSON.stringify({ protocol: "getapis", requestId: "2", ok: true, data: "right", error: null }));
  assert.equal(await second, "right");
  client.dispose();
  await assert.rejects(first, { code: "disposed" });
});

test("rejects native errors, timeouts, missing bridge, and disposal", async () => {
  const channel = new FakeChannel();
  let id = 0;
  const client = new ShellClient({ channel, createId: () => String(++id), timeoutMs: 20 });
  const error = client.call("deviceinfo");
  channel.respond({ protocol: "deviceinfo", requestId: "1", ok: false, data: null, error: "failed" });
  await assert.rejects(error, { code: "native_error", message: "failed" });
  await assert.rejects(client.call("deviceinfo"), { code: "timeout" });
  const pending = client.call("deviceinfo");
  client.dispose();
  await assert.rejects(pending, { code: "disposed" });
  await assert.rejects(client.call("deviceinfo"), { code: "disposed" });
  assert.equal(channel.listeners.size, 0);
  await assert.rejects(new ShellClient({ channel: null }).call("deviceinfo"), { code: "unavailable" });
});

test("encodes parameters and rejects conflicting or duplicate request IDs", async () => {
  const channel = new FakeChannel();
  const client = new ShellClient({ channel, createId: () => "same" });
  const pending = client.call("tts", { payload: "Hello world", parameters: { voice: "zh-CN" } });
  const parsed = new URL(channel.messages[0]);
  assert.equal(parsed.searchParams.get("voice"), "zh-CN");
  assert.equal(parsed.searchParams.get("requestId"), "same");
  assert.match(parsed.searchParams.get("session"), /^[a-f0-9]{32}$/);
  await assert.rejects(client.call("tts"), { code: "invalid_request" });
  await assert.rejects(client.call("tts", { parameters: { RequestID: "bad" } }), { code: "invalid_request" });
  await assert.rejects(client.call("tts", { parameters: { voice: "x", VOICE: "y" } }), { code: "invalid_request" });
  channel.respond({ protocol: "tts", requestId: "same", ok: true, data: {}, error: null, session: parsed.searchParams.get("session") });
  await pending;
  client.dispose();
});

test("authorizes a challenge only for the matching live speech session", async () => {
  const channel = new FakeChannel();
  const client = new ShellClient({ channel, createId: () => "id" });
  const pending = client.call("tts", { payload: "hello" });
  const session = new URL(channel.messages[0]).searchParams.get("session");
  const challenge = "A".repeat(64);
  channel.respond({ type: "bridge-challenge", protocol: "tts", requestId: "id", session: "old", challenge });
  assert.equal(channel.messages.length, 1);
  channel.respond({ type: "bridge-challenge", protocol: "tts", requestId: "id", session, challenge });
  channel.respond({ type: "bridge-challenge", protocol: "tts", requestId: "id", session, challenge });
  assert.equal(channel.messages.length, 2);
  assert.equal(channel.messages[1], `bridgeack://${challenge}?requestId=id`);
  channel.respond({ protocol: "tts", requestId: "id", ok: true, data: "old", error: null, session: "old" });
  channel.respond({ protocol: "tts", requestId: "id", ok: true, data: "new", error: null, session });
  assert.equal(await pending, "new");
  client.dispose();
});

test("stale speech messages cannot affect a reused request ID", async () => {
  const channel = new FakeChannel();
  const client = new ShellClient({ channel, createId: () => "same", timeoutMs: 15 });
  const old = client.call("tts", { payload: "old" });
  const oldSession = new URL(channel.messages[0]).searchParams.get("session");
  await assert.rejects(old, { code: "timeout" });
  const current = client.call("tts", { payload: "new", timeoutMs: 1000 });
  const session = new URL(channel.messages[1]).searchParams.get("session");
  assert.notEqual(session, oldSession);
  const challenge = "B".repeat(64);
  channel.respond({ type: "bridge-challenge", protocol: "tts", requestId: "same", session: oldSession, challenge });
  channel.respond({ protocol: "tts", requestId: "same", session: oldSession, ok: true, data: "old", error: null });
  assert.equal(channel.messages.length, 2);
  channel.respond({ type: "bridge-challenge", protocol: "tts", requestId: "same", session, challenge });
  channel.respond({ protocol: "tts", requestId: "same", session, ok: true, data: "new", error: null });
  assert.equal(await current, "new");
  client.dispose();
});

test("supports two-phase speech over an Apple promise channel", async () => {
  let session;
  const channel = {
    postMessage(request) {
      const url = new URL(request);
      const requestId = url.searchParams.get("requestId");
      if (url.protocol === "tts:") {
        session = url.searchParams.get("session");
        return Promise.resolve(JSON.stringify({
          type: "bridge-challenge", protocol: "tts", requestId, session, challenge: "C".repeat(64)
        }));
      }
      assert.equal(url.protocol, "bridgeack:");
      return Promise.resolve(JSON.stringify({ protocol: "tts", requestId, session, ok: true, data: "spoken", error: null }));
    }
  };
  const client = new ShellClient({ channel, createId: () => "apple-speech" });
  assert.equal(await client.call("tts", { payload: "hello" }), "spoken");
  client.dispose();
});

test("supports two-phase speech over Android string messages", async () => {
  const channel = new FakeChannel();
  const client = new ShellClient({ channel, createId: () => "android-speech" });
  const pending = client.call("tts", { payload: "hello" });
  const session = new URL(channel.messages[0]).searchParams.get("session");
  channel.respond(JSON.stringify({ type: "bridge-challenge", protocol: "tts", requestId: "android-speech", session, challenge: "D".repeat(64) }));
  assert.equal(channel.messages.length, 2);
  channel.respond(JSON.stringify({ protocol: "tts", requestId: "android-speech", session, ok: true, data: "spoken", error: null }));
  assert.equal(await pending, "spoken");
  client.dispose();
});

test("scan requires its own live session and reports cancellation", async () => {
  const channel = new FakeChannel();
  let id = 0;
  const client = new ShellClient({ channel, createId: () => id++ === 0 ? "scan" : "another" });
  const pending = client.call("scan", { timeoutMs: 1000 });
  const session = new URL(channel.messages[0]).searchParams.get("session");
  await assert.rejects(client.call("scan", { parameters: { session: "override" } }), { code: "invalid_request" });
  channel.respond({ type: "bridge-challenge", protocol: "scan", requestId: "scan", session: "old", challenge: "A".repeat(64) });
  assert.equal(channel.messages.length, 1);
  channel.respond({ type: "bridge-challenge", protocol: "scan", requestId: "scan", session, challenge: "A".repeat(64) });
  assert.equal(channel.messages.length, 2);
  channel.respond({ protocol: "scan", requestId: "scan", session: "old", ok: true, data: { value: "old" }, error: null });
  channel.respond({ protocol: "scan", requestId: "scan", session, ok: false, data: null, error: "Scan cancelled." });
  await assert.rejects(pending, { code: "native_error", message: "Scan cancelled." });
  client.dispose();
});

test("scan works over Apple promise replies", async () => {
  let session;
  const channel = {
    postMessage(request) {
      const url = new URL(request);
      const requestId = url.searchParams.get("requestId");
      if (url.protocol === "scan:") {
        session = url.searchParams.get("session");
        return Promise.resolve(JSON.stringify({
          type: "bridge-challenge", protocol: "scan", requestId, session, challenge: "E".repeat(64)
        }));
      }
      assert.equal(url.protocol, "bridgeack:");
      return Promise.resolve(JSON.stringify({ protocol: "scan", requestId, session, ok: true, data: { value: "123", source: "Camera" }, error: null }));
    }
  };
  const client = new ShellClient({ channel, createId: () => "apple-scan" });
  assert.deepEqual(await client.call("scan"), { value: "123", source: "Camera" });
  client.dispose();
});

test("reminders use a session-bound challenge and return the scheduled ID", async () => {
  const channel = new FakeChannel();
  const client = new ShellClient({ channel, createId: () => "reminder" });
  const pending = client.call("reminder", {
    payload: "schedule",
    parameters: { time: "2030-01-02T09:30", message: "Check machine" }
  });
  const url = new URL(channel.messages[0]);
  const session = url.searchParams.get("session");
  assert.equal(url.searchParams.get("time"), "2030-01-02T09:30");
  channel.respond({ type: "bridge-challenge", protocol: "reminder", requestId: "reminder", session, challenge: "F".repeat(64) });
  assert.equal(channel.messages.length, 2);
  channel.respond({ protocol: "reminder", requestId: "reminder", session: "old", ok: true, data: { id: 1 }, error: null });
  channel.respond({ protocol: "reminder", requestId: "reminder", session, ok: true, data: { id: 1000001 }, error: null });
  assert.deepEqual(await pending, { id: 1000001 });
  client.dispose();
});

for (const protocol of ["print", "printble"]) {
test(`${protocol} challenges are bound to the current session`, async () => {
  const channel = new FakeChannel();
  let id = 0;
  const client = new ShellClient({ channel, createId: () => String(++id) });
  const pending = client.call(protocol, { payload: "ORDER 1\nITEM" });
  const request = new URL(channel.messages[0]);
  const session = request.searchParams.get("session");
  await assert.rejects(client.call(protocol, { parameters: { session: "override" } }), { code: "invalid_request" });
  channel.respond({ type: "bridge-challenge", protocol, requestId: "1", session: "old", challenge: "A".repeat(64) });
  assert.equal(channel.messages.length, 1);
  channel.respond({ type: "bridge-challenge", protocol, requestId: "1", session, challenge: "A".repeat(64) });
  assert.equal(channel.messages.length, 2);
  channel.respond({ protocol, requestId: "1", session: "old", ok: true, data: { sent: true }, error: null });
  channel.respond({ protocol, requestId: "1", session, ok: true, data: { sent: true }, error: null });
  assert.deepEqual(await pending, { sent: true });
  client.dispose();
});
}

test("handles transport exceptions without retaining pending requests", async () => {
  const channel = new FakeChannel();
  channel.postMessage = () => { throw new Error("offline"); };
  const client = new ShellClient({ channel, createId: () => "id" });
  await assert.rejects(client.call("deviceinfo"), { code: "transport_error" });
  assert.equal(client.pending.size, 0);
  client.dispose();
});

test("rejects malformed calls and unavailable ID generation", async () => {
  const channel = new FakeChannel();
  const client = new ShellClient({ channel, createId: () => { throw new Error("not available"); } });
  await assert.rejects(client.call(undefined), { code: "invalid_request" });
  await assert.rejects(client.call("getapis", { timeoutMs: 2147483648 }), { code: "invalid_request" });
  await assert.rejects(client.call("getapis"), { code: "unavailable" });
  client.dispose();
});

test("complete course examples match their source files", async () => {
  const examples = [
    ["05-secure-native-bridge.md", "csharp", "src/MauiH5Shell.Core/Bridge/NativeProtocol.cs"],
    ["06-device-info.md", "csharp", "src/MauiH5Shell.Core/Bridge/BridgeNavigationState.cs"],
    ["06-device-info.md", "csharp", "src/MauiH5Shell.App/NativeDeviceBridge.cs"],
    ["07-barcode-scanning.md", "csharp", "src/MauiH5Shell.App/BarcodeScannerPage.xaml.cs"],
    ["07-barcode-scanning.md", "csharp", "src/MauiH5Shell.Core/Scanning/ScanInput.cs"],
    ["08-text-to-speech.md", "csharp", "src/MauiH5Shell.Core/Bridge/BridgeChallengeStore.cs"],
    ["09-local-reminders.md", "csharp", "src/MauiH5Shell.Core/Reminders/ReminderValidation.cs"],
    ["09-local-reminders.md", "csharp", "src/MauiH5Shell.Core/Reminders/ReminderIds.cs"],
    ["09-local-reminders.md", "csharp", "src/MauiH5Shell.App/ReminderScheduler.cs"],
    ["10-escpos-basics.md", "csharp", "src/MauiH5Shell.Core/Printing/EscPosReceipt.cs"],
    ["10-escpos-basics.md", "csharp", "src/MauiH5Shell.Core/Printing/MonochromeRaster.cs"],
    ["11-network-printing.md", "csharp", "src/MauiH5Shell.Core/Printing/PrintableReceipt.cs"],
    ["11-network-printing.md", "csharp", "src/MauiH5Shell.Core/Printing/TcpReceiptPrinter.cs"],
    ["11-network-printing.md", "csharp", "src/MauiH5Shell.Core/Printing/BridgePrintRequest.cs"],
    ["11-network-printing.md", "csharp", "src/MauiH5Shell.App/PrintBridge.cs"],
    ["12-bluetooth-printing.md", "csharp", "src/MauiH5Shell.Core/Printing/BleChunkWriter.cs"],
    ["13-web-sdk-and-demo.md", "javascript", "web/shell-sdk/shell-sdk.mjs"],
    ["16-device-extensions.md", "csharp", "src/MauiH5Shell.Core/Scanning/ScanInput.cs"],
    ["16-device-extensions.md", "xml", "src/MauiH5Shell.App/BarcodeScannerPage.xaml"]
  ];
  const root = new URL("../../", import.meta.url);
  const normalize = text => text.replace(/^\uFEFF/, "").split(/\r?\n/).map(line => line.trim()).filter(Boolean).join("\n");
  for (const [articleName, language, sourcePath] of examples) {
    const article = await readFile(new URL(`docs/blog/${articleName}`, root), "utf8");
    const source = normalize(await readFile(new URL(sourcePath, root), "utf8"));
    const blocks = [...article.matchAll(new RegExp("```" + language + "\\s*\\r?\\n([\\s\\S]*?)\\r?\\n```", "g"))];
    assert.ok(blocks.some(block => normalize(block[1]) === source), `${articleName} does not contain ${sourcePath}`);
  }
});

test("navigation tutorial methods match the current page", async () => {
  const root = new URL("../../", import.meta.url);
  const article = await readFile(new URL("docs/blog/04-navigation-and-recovery.md", root), "utf8");
  const source = await readFile(new URL("src/MauiH5Shell.App/MainPage.xaml.cs", root), "utf8");
  const normalize = text => text.replace(/^\uFEFF/, "").split(/\r?\n/).map(line => line.trim()).filter(Boolean).join("\n");
  const blocks = [...article.matchAll(/```csharp\s*\r?\n([\s\S]*?)\r?\n```/g)].map(match => normalize(match[1]));
  const page = normalize(source);
  for (const method of ["OnSettingsClicked", "OnNavigating", "OnNavigated"]) {
    const block = blocks.find(code => code.startsWith(`private ${method === "OnSettingsClicked" ? "async void" : "void"} ${method}(`));
    assert.ok(block && page.includes(block), `${method} tutorial code differs from MainPage.xaml.cs`);
  }
});
