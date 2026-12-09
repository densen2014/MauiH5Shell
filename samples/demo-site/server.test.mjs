import test from "node:test";
import assert from "node:assert/strict";
import { createDemoServer } from "./server.mjs";

test("serves only demo assets with suitable MIME types", async () => {
  const server = createDemoServer();
  await new Promise(resolve => server.listen(0, "127.0.0.1", resolve));
  const origin = `http://127.0.0.1:${server.address().port}`;
  try {
    const page = await fetch(`${origin}/demo/index.html`);
    assert.equal(page.status, 200);
    assert.match(page.headers.get("content-type"), /^text\/html/);
    assert.match(await page.text(), /MAUI H5 Shell/);
    const module = await fetch(`${origin}/shell-sdk/shell-sdk.mjs`);
    assert.match(module.headers.get("content-type"), /^text\/javascript/);
    assert.equal((await fetch(`${origin}/demo/pos.html`)).status, 200);
    assert.match((await fetch(`${origin}/demo/pos.mjs`)).headers.get("content-type"), /^text\/javascript/);
    assert.match((await fetch(`${origin}/demo/pos-model.mjs`)).headers.get("content-type"), /^text\/javascript/);
    assert.equal((await fetch(`${origin}/README.md`)).status, 404);
    assert.equal((await fetch(`${origin}/demo/index.html`, { method: "POST" })).status, 405);
  } finally {
    await new Promise((resolve, reject) => server.close(error => error ? reject(error) : resolve()));
  }
});
