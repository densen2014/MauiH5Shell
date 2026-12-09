import { createServer } from "node:http";
import { readFile } from "node:fs/promises";
import { fileURLToPath } from "node:url";

const web = new URL("../../web/", import.meta.url);
const files = new Map([
  ["/demo/index.html", ["demo/index.html", "text/html; charset=utf-8"]],
  ["/demo/device-info.html", ["demo/device-info.html", "text/html; charset=utf-8"]],
  ["/demo/scan.html", ["demo/scan.html", "text/html; charset=utf-8"]],
  ["/demo/speech.html", ["demo/speech.html", "text/html; charset=utf-8"]],
  ["/demo/reminder.html", ["demo/reminder.html", "text/html; charset=utf-8"]],
  ["/demo/print.html", ["demo/print.html", "text/html; charset=utf-8"]],
  ["/demo/pos.html", ["demo/pos.html", "text/html; charset=utf-8"]],
  ["/demo/pos.mjs", ["demo/pos.mjs", "text/javascript; charset=utf-8"]],
  ["/demo/pos-model.mjs", ["demo/pos-model.mjs", "text/javascript; charset=utf-8"]],
  ["/demo/demo.css", ["demo/demo.css", "text/css; charset=utf-8"]],
  ["/demo/demo-theme.mjs", ["demo/demo-theme.mjs", "text/javascript; charset=utf-8"]],
  ["/shell-sdk/shell-sdk.mjs", ["shell-sdk/shell-sdk.mjs", "text/javascript; charset=utf-8"]]
]);

export function createDemoServer() {
  return createServer(async (request, response) => {
    if (request.method !== "GET") {
      response.writeHead(405, { Allow: "GET" }).end();
      return;
    }

    const path = request.url?.split("?", 1)[0];
    const file = files.get(path);
    if (!file) {
      response.writeHead(404).end("Not found");
      return;
    }

    try {
      const body = await readFile(new URL(file[0], web));
      response.writeHead(200, {
        "Content-Type": file[1],
        "X-Content-Type-Options": "nosniff",
        "Cache-Control": "no-store"
      }).end(body);
    } catch (error) {
      console.error("Could not read demo asset:", error);
      response.writeHead(500).end("Could not read demo asset");
    }
  });
}

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  const server = createDemoServer();
  server.on("error", error => {
    console.error("Could not start demo server:", error);
    process.exitCode = 1;
  });
  server.listen(8080, "127.0.0.1", () => {
    console.log("Demo: http://127.0.0.1:8080/demo/index.html");
  });
}
