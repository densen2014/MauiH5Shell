# 第 13 篇：整理 H5 SDK 和演示页面

上一章通过 BLE 分包向打印机发送小票。回到网页端，我们不必在每个按钮里重复生成请求 ID、监听回调和处理超时。本章把 Windows WebView2、Android WebKit 和 Apple WebKit 消息通道封装为小型 JavaScript 模块，使用统一的协议与结果字段。

## 1. 从页面调用

`web/shell-sdk/shell-sdk.mjs` 导出 `ShellClient`。部署时保持它与 `web/demo` 的相对目录结构，优先使用 HTTPS；内网 HTTP 仅在了解明文风险后使用。服务器须以 JavaScript MIME 类型提供 `.mjs` 文件。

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

`web/demo/index.html` 汇总了这些页面的入口，支持在演示目录中切换明暗主题。Windows 和 Android 的应用内演示可调用各自支持的原生能力；其他平台可将 `web/demo` 和 `web/shell-sdk` 按目录结构部署在站点。HTTP 页面可能被篡改，应优先使用 HTTPS。普通浏览器打开本地文件没有原生桥。

尚未设置首页时，应用直接显示随应用打包的本地演示。点击悬浮的“工具”按钮可展开刷新、设置和扫码，闲置后自动收起。设置 HTTP、HTTPS 或本地 `file:///` 首页后，启动时优先打开已保存的地址。文件必须可由应用读取，平台 WebView 可能限制本地脚本模块和资源。iOS 和 Mac Catalyst 的内置 `HybridWebView` 预览尚不连接设备桥。

Windows 使用 WebView2 虚拟主机把应用目录中的 `wwwroot` 映射到 `https://mauih5shell.invalid`。**各平台已接入的原生桥不限制来源**：应用内有桥接的 WebView 所打开的任意来源主页面都能请求原生能力，包括设备信息和扫码。应只加载可信内容；HTTP 页面可能被网络篡改，恶意或存在 XSS 的页面可直接调用原生功能。桥接仍检查活动页面和导航状态，打印和提醒仍须用户确认。

### 本机预览

安装 Node.js 后，在仓库根目录运行：

```powershell
node .\samples\demo-site\server.mjs
```

在同一台电脑的浏览器中打开 `http://127.0.0.1:8080/demo/index.html`，可以依次打开演示页面并切换明暗主题。普通浏览器没有原生消息通道，因此设备按钮会提示不可用；这不是扫码或打印故障。完成后在运行服务器的终端按 Ctrl+C。

打印演示可以选择 Code 128 条码、二维码和切纸；原生打印页显示结构化内容并要求确认，打印机需支持对应 ESC/POS 指令及切刀。销售演示提供本地商品的新增、编辑、删除，扫码或手输加入购物车、标签、小票及演示结账；数据保存在浏览器本地，不处理支付、不连接真实商品数据库。购物车保留商品加入时的名称和价格快照；改价后需删除并重新加入才能使用新价格。为兼容当前打印文本编码，商品编码和品名限可打印 ASCII。

销售演示分为“商品管理”“销售”和“最近小票”三个标签页。商品标签和小票各自可选择打印连接，切换时保持同步；完成演示销售后自动进入小票页。

例如，在部署到同一站点的模块脚本中，可按下面方式请求打印；用户仍需在原生界面选择打印机并确认：

```javascript
import { ShellClient } from "../shell-sdk/shell-sdk.mjs";

const client = new ShellClient();
const receipt = {
  text: "DEMO SALE\nAPPLE x2 5.00\nTOTAL 5.00",
  barcode: "ORDER123",
  qr: "ORDER123",
  cut: true
};
try {
  const capabilities = await client.call("getapis");
  if (!capabilities.features.includes("print") || !capabilities.features.includes("structuredprint")) {
    throw new Error("Structured network printing is unavailable.");
  }
  await client.call("print", {
    payload: JSON.stringify(receipt),
    parameters: { format: "structured-v1" },
    timeoutMs: 120000
  });
  console.log("Data sent; check the printer.");
} catch (error) {
  console.error(error.message);
} finally {
  client.dispose();
}
```

使用 Android BLE 时将协议名换成 `printble`，并在原生页面选择设备和可写特征。条码、二维码和切刀是否工作取决于打印机；发送成功不等于已出纸。发送失败或超时后应先检查纸面，避免重复打印。

此服务器只监听开发机的回环地址，不是生产部署方案。模拟器或手机的 `127.0.0.1` 不一定指向开发机；要在其他设备测试，需要将网页部署到设备可访问的受控站点，并在应用设置中配置该站点的首页地址。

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

SDK 还将格式正确的原生结果转发为 `mauih5shell:native-result` DOM 事件，供手动监听的页面使用；旧事件名称需要迁移。Apple Promise 回复仅能匹配其原请求，超时后旧回复不会影响重用相同 ID 的新请求。本项目用平台消息发送，而非跳转 `location.href`。超时只表示页面未及时收到结果，不能证明具有副作用的原生操作没有发生；不能自动重试打印。

## 3. 完整 SDK

把下面的代码保存为 `web/shell-sdk/shell-sdk.mjs`；调用页面使用前面的 `import` 语句引入：

```javascript
function randomId() {
  const bytes = globalThis.crypto.getRandomValues(new Uint8Array(16));
  return Array.from(bytes, value => value.toString(16).padStart(2, "0")).join("");
}

function defaultChannel() {
  const page = globalThis.window;
  if (page?.location?.hostname === "0.0.0.1" &&
      ["https:", "app:"].includes(page.location.protocol)) {
    return page?.MauiH5Shell ?? page?.webkit?.messageHandlers?.MauiH5Shell;
  }
  return page?.chrome?.webview ?? page?.MauiH5Shell ?? page?.webkit?.messageHandlers?.MauiH5Shell;
}

export class NativeBridgeError extends Error {
  constructor(code, message) {
    super(message);
    this.name = "NativeBridgeError";
    this.code = code;
  }
}

export class ShellClient {
  constructor({ channel = defaultChannel(), timeoutMs = 15000, createId = randomId } = {}) {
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
        session = randomId();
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
      globalThis.window.dispatchEvent(new CustomEvent("mauih5shell:native-result", { detail: result }));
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

`web/demo/device-info.html` 展示能力和设备信息，并按中文、英语或西班牙语显示必要文案。原生桥不再根据首页来源授权；不要在应用内加载不受信任的网页。

## 5. 运行测试

使用 Node.js 自带测试运行器：

```powershell
node --test .\web\shell-sdk\shell-sdk.test.mjs
```

测试包括乱序及重复响应、协议不匹配、错误、超时、清理、参数编码、重复 ID 和传输异常。真实 WebView 中还应验证主框架、跨站导航与平台差异。

下一篇把核心测试、网页测试和设备验证组织成一套可重复执行的检查流程。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
