import test from "node:test";
import assert from "node:assert/strict";
import { ShellClient } from "./shell-sdk.mjs";

class FakeChannel {
  listeners = new Set();
  messages = [];
  addEventListener(_, listener) { this.listeners.add(listener); }
  removeEventListener(_, listener) { this.listeners.delete(listener); }
  postMessage(message) { this.messages.push(message); }
  respond(data) { for (const listener of this.listeners) listener({ data }); }
}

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
  assert.equal(channel.messages[0], "tts://Hello%20world?voice=zh-CN&requestId=same");
  await assert.rejects(client.call("tts"), { code: "invalid_request" });
  await assert.rejects(client.call("tts", { parameters: { RequestID: "bad" } }), { code: "invalid_request" });
  await assert.rejects(client.call("tts", { parameters: { voice: "x", VOICE: "y" } }), { code: "invalid_request" });
  channel.respond({ protocol: "tts", requestId: "same", ok: true, data: {}, error: null });
  await pending;
  client.dispose();
});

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
