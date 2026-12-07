# 第 13 篇：整理 H5 SDK 和演示页面

网页不必在每个按钮里重复生成请求 ID、监听回调和处理超时。本章把 Windows WebView2、Android WebKit 和 Apple WebKit 消息通道封装为小型 JavaScript 模块，并继续使用 FichUp 风格的协议与结果字段。

## 1. 从页面调用

`web/shell-sdk/shell-sdk.mjs` 导出 `ShellClient`。部署时保持它与 `web/demo` 的相对目录结构，使用 HTTPS，服务器须以 JavaScript MIME 类型提供 `.mjs` 文件。

```javascript
import { ShellClient } from "../shell-sdk/shell-sdk.mjs";

const client = new ShellClient();
try {
  const capabilities = await client.call("getapis");
  if (capabilities.features.includes("deviceinfo")) {
    const info = await client.call("deviceinfo");
    console.log(info);
  }
} catch (error) {
  console.error(error.code, error.message);
}
```

各平台消息通道均提供 `getapis`、`deviceinfo`、`tts` 和 `scan`；Android/iOS 还提供需用户确认的 `reminder`，Windows/Android 提供需用户确认的网络小票 `print`，Android 另有 BLE 小票 `printble`。Android 需要支持 Web Message Listener 的系统 WebView。普通浏览器会得到 `unavailable`。扫码调用可参见 `web/demo/scan.html`，提醒与打印调用参见 `web/demo/reminder.html`、`web/demo/print.html`；扫码结果通过 `textContent` 展示，不把识别文本作为 HTML 或命令执行。

## 2. 请求和结果如何对应

SDK 生成 `requestId`，对正文和参数编码，记录等待中的 Promise，然后通过 Windows `window.chrome.webview`、Android `window.MauiH5Shell` 或 Apple `window.webkit.messageHandlers.MauiH5Shell` 的 `postMessage` 发送字符串。Android 返回 JSON 字符串，Windows 返回 JSON 对象；Apple 的 `postMessage` 返回 Promise，其结果为 JSON 字符串。SDK 统一验证结果结构、协议和 ID：

```javascript
const pending = this.pending.get(result.requestId);
if (!pending || pending.protocol !== result.protocol) {
  return;
}
clearTimeout(pending.timer);
this.pending.delete(result.requestId);
if (result.ok) {
  pending.resolve(result.data);
} else {
  pending.reject(new NativeBridgeError("native_error", result.error));
}
```

SDK 还将格式正确的原生结果转发为 `fichup:native-result` DOM 事件，兼容手动监听的页面。Apple Promise 回复仅能匹配其原请求，超时后旧回复不会影响重用相同 ID 的新请求。与 FichUp 原有实现不同，本项目用平台消息发送，而非跳转 `location.href`。超时只表示页面未及时收到结果，不能证明具有副作用的原生操作没有发生；不能自动重试打印。

## 3. 完整 SDK

把下面的代码保存为 `web/shell-sdk/shell-sdk.mjs`；调用页面使用前面的 `import` 语句引入：

```javascript
export class NativeBridgeError extends Error {
  constructor(code, message) {
    super(message);
    this.name = "NativeBridgeError";
    this.code = code;
  }
}

export class ShellClient {
  constructor({ channel = globalThis.window?.chrome?.webview ?? globalThis.window?.MauiH5Shell ?? globalThis.window?.webkit?.messageHandlers?.MauiH5Shell, timeoutMs = 15000, createId = () => globalThis.crypto.randomUUID() } = {}) {
    if (!Number.isFinite(timeoutMs) || timeoutMs <= 0 || timeoutMs > 2147483647) {
      throw new RangeError("timeoutMs must be positive.");
    }
    this.channel = channel;
    this.timeoutMs = timeoutMs;
    this.createId = createId;
    this.pending = new Map();
    this.disposed = false;
    this.onMessage = event => this.handleMessage(event.data);
    this.channel?.addEventListener?.("message", this.onMessage);
  }

  call(protocol, { payload = "", parameters = {}, timeoutMs = this.timeoutMs } = {}) {
    if (this.disposed) {
      return Promise.reject(new NativeBridgeError("disposed", "The native client is disposed."));
    }
    if (!this.channel) {
      return Promise.reject(new NativeBridgeError("unavailable", "The native channel is unavailable."));
    }
    if (typeof protocol !== "string" || !/^[a-z][a-z0-9]*$/.test(protocol) || typeof payload !== "string" ||
        !Number.isFinite(timeoutMs) || timeoutMs <= 0 || timeoutMs > 2147483647 ||
        !parameters || typeof parameters !== "object" || Array.isArray(parameters)) {
      return Promise.reject(new NativeBridgeError("invalid_request", "Invalid native request."));
    }

    let requestId;
    try {
      requestId = this.createId();
    } catch (error) {
      return Promise.reject(new NativeBridgeError("unavailable", "Cannot create a request ID."));
    }
    if (typeof requestId !== "string" || !requestId.trim() || requestId.length > 128 || this.pending.has(requestId)) {
      return Promise.reject(new NativeBridgeError("invalid_request", "A unique request ID is required."));
    }

    const query = new URLSearchParams();
    const names = new Set();
    for (const [key, value] of Object.entries(parameters)) {
      const normalized = key.toLowerCase();
      if (!key.trim() || normalized === "requestid" || (["tts", "scan", "reminder", "print", "printble"].includes(protocol) && normalized === "session") ||
          names.has(normalized) || typeof value !== "string") {
        return Promise.reject(new NativeBridgeError("invalid_request", "Invalid native request parameter."));
      }
      names.add(normalized);
      query.append(key, value);
    }
    query.set("requestId", requestId);
    let session = null;
    if (["tts", "scan", "reminder", "print", "printble"].includes(protocol)) {
      try {
        session = globalThis.crypto.randomUUID().replaceAll("-", "");
      } catch {
        return Promise.reject(new NativeBridgeError("unavailable", "Cannot create a document session."));
      }
      query.set("session", session);
    }
    const request = `${protocol}://${encodeURIComponent(payload)}?${query}`;
    if (request.length > 8192) {
      return Promise.reject(new NativeBridgeError("invalid_request", "Native request is too long."));
    }

    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        this.pending.delete(requestId);
        reject(new NativeBridgeError("timeout", "The native request timed out."));
      }, timeoutMs);
      const requestState = { protocol, resolve, reject, timer, session, challenged: false };
      this.pending.set(requestId, requestState);
      try {
        this.send(request, requestId, requestState);
      } catch (error) {
        clearTimeout(timer);
        this.pending.delete(requestId);
        reject(new NativeBridgeError("transport_error", String(error)));
      }
    });
  }

  send(request, requestId, requestState) {
    const reply = this.channel.postMessage(request);
    if (reply && typeof reply.then === "function") {
      Promise.resolve(reply).then(
        result => {
          if (this.pending.get(requestId) === requestState) {
            this.handleMessage(result, requestId);
          }
        },
        error => {
          if (this.pending.get(requestId) === requestState) {
            clearTimeout(requestState.timer);
            this.pending.delete(requestId);
            requestState.reject(new NativeBridgeError("transport_error", String(error)));
          }
        }
      );
    }
  }

  handleMessage(result, expectedRequestId = null) {
    if (typeof result === "string") {
      try {
        result = JSON.parse(result);
      } catch {
        return;
      }
    }
    if (result?.type === "bridge-challenge") {
      const pending = this.pending.get(result.requestId);
      if (!pending || pending.challenged || pending.protocol !== result.protocol ||
          !pending.session || result.session !== pending.session ||
          (expectedRequestId !== null && expectedRequestId !== result.requestId) ||
          typeof result.challenge !== "string" || !/^[A-F0-9]{64}$/.test(result.challenge)) {
        return;
      }
      pending.challenged = true;
      try {
        this.send(`bridgeack://${result.challenge}?requestId=${encodeURIComponent(result.requestId)}`, result.requestId, pending);
      } catch (error) {
        clearTimeout(pending.timer);
        this.pending.delete(result.requestId);
        pending.reject(new NativeBridgeError("transport_error", String(error)));
      }
      return;
    }
    if (!result || typeof result !== "object" || typeof result.requestId !== "string" ||
        (expectedRequestId !== null && result.requestId !== expectedRequestId) ||
        typeof result.protocol !== "string" || typeof result.ok !== "boolean" ||
        !Object.hasOwn(result, "data") || !Object.hasOwn(result, "error")) {
      return;
    }
    const pending = this.pending.get(result.requestId);
    if (pending?.session && pending.session !== result.session) {
      return;
    }
    if (globalThis.window && typeof globalThis.CustomEvent === "function") {
      globalThis.window.dispatchEvent(new CustomEvent("fichup:native-result", { detail: result }));
    }
    if (!pending || pending.protocol !== result.protocol) {
      return;
    }
    clearTimeout(pending.timer);
    this.pending.delete(result.requestId);
    if (result.ok) {
      pending.resolve(result.data);
    } else {
      pending.reject(new NativeBridgeError("native_error", typeof result.error === "string" ? result.error : "Native operation failed."));
    }
  }

  dispose() {
    if (this.disposed) {
      return;
    }
    this.disposed = true;
    this.channel?.removeEventListener?.("message", this.onMessage);
    for (const pending of this.pending.values()) {
      clearTimeout(pending.timer);
      pending.reject(new NativeBridgeError("disposed", "The native client is disposed."));
    }
    this.pending.clear();
  }
}
```

`tts`、`scan`、`reminder`、`print` 和 `printble` 都使用随机会话和一次性挑战；只接收仍在等待中的同一请求的确认。各平台是否开放某项能力仍以 `getapis` 为准。

## 4. 清理和错误

`call` 支持并发，拒绝重复 ID、无效参数和超长请求；超时、原生错误、传输异常及不可用通道分别提供错误代码。`dispose()` 删除监听并拒绝所有未完成请求。演示页在 `pagehide` 清理，在页面从浏览器后退缓存恢复时重新创建客户端。

`web/demo/device-info.html` 展示能力和设备信息，并按中文、英语或西班牙语显示必要文案。不要把示例部署到不受自己控制的站点：原生端根据已设置首页的同源策略授权。

## 5. 运行测试

使用 Node.js 自带测试运行器：

```powershell
node --test .\web\shell-sdk\shell-sdk.test.mjs
```

测试包括乱序及重复响应、协议不匹配、错误、超时、清理、参数编码、重复 ID 和传输异常。真实 WebView 中还应验证主框架、跨站导航与平台差异。

[返回系列总序](00-foreword.md)
