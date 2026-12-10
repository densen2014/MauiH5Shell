# DensenDock 功能与网页对接指南

本文对应 `course/v2/release-preparation` 分支；课程章节可能没有这里的全部功能。DensenDock 是 MAUI Hybrid Application Shell，作为 H5 页面容器和多业务模块统一入口，通过 Native / JavaScript Bridge 接入原生设备能力；Android PDA 可使用相机或键盘式扫码输入。项目仍是教学与开发示例，不保证直接满足生产或商店审核要求。

## 应用版本与构建

同一工程提供两个构建版本，功能相同，名称、标识和图标不同；商店版使用机器人 Hub 图标及启动图，课程版保留网页窗口标识。狐狸 SVG 保留在 `src/MauiH5Shell.App/Resources/Brand/fox.svg` 作为备选，当前应用不会动态切换桌面图标。

| `AppVariant` | 显示名称 | Android / Apple 应用标识 |
| --- | --- | --- |
| `Store`（默认） | DensenDock | `es.densen.densendock` |
| `Course` | DensenDock Course | `es.densen.densendock.course` |

```powershell
dotnet build .\src\MauiH5Shell.App\MauiH5Shell.App.csproj -f net11.0-android37.0 -c Release -p:AppVariant=Store
dotnet build .\src\MauiH5Shell.App\MauiH5Shell.App.csproj -f net11.0-android37.0 -c Release -p:AppVariant=Course
```

构建中间文件及输出按版本分开；两版在 Android 和 Apple 上使用独立应用身份，可并存且数据相互独立。二者及旧的 `com.companyname.mauih5shell.app` 互不构成升级，原首页等数据不会自动迁移；保留旧版数据需自行迁移。应用标识正式发布后不宜更改。`AppVariant` 只接受 `Store` 或 `Course`；课程分支仍保留其各自的历史配置。

Windows 当前为非打包应用，以上应用标识不能保证 Windows 版本并存；商店包身份和发布者仍为占位配置，须按 Microsoft Store 分配的信息设置。发布 Android AAB 或 Apple 应用还需对应身份、签名与各自商店记录；构建不等于签名上架。名称及标识是否可注册、是否涉及商标须在正式发布前核验。

## 功能与平台

- 首页加载 HTTP、HTTPS 或应用有权读取的本地 `file:///` 页面；未设置首页时使用内置演示。地址保存在本机；不支持 `file://host/...`。本地资源、模块和文件权限受平台 WebView 限制。
- 悬浮工具栏可展开、拖动并贴靠左右边缘，位置保存在本机；包含刷新、设置和扫码。设置菜单还提供返回、首页、切换本地演示、朗读、提醒及打印入口，具体能力取决于平台。
- Android PDA 扫码支持相机及将扫码结果作为键盘输入的设备；不包含所有厂商的广播或专有 SDK 集成，需按型号自行扩展并验证。
- 系列课程见[课程总序](blog/00-foreword.md)，项目结构为 MAUI 应用 `src/MauiH5Shell.App`、独立核心库 `src/MauiH5Shell.Core`、网页 SDK `web/shell-sdk`、演示 `web/demo`。

| 网页能力（`getapis.features`） | Windows | Android | iOS | Mac Catalyst |
| --- | --- | --- | --- | --- |
| `getapis`, `deviceinfo`, `scan`, `tts`, `toolbar`, `theme` | ✓ | ✓ | ✓ | ✓ |
| `reminder` | — | ✓ | ✓ | — |
| `print`, `structuredprint`（网络） | ✓ | ✓ | — | — |
| `printble`, `structuredprint`（蓝牙 BLE） | — | ✓ | — | — |

以上指已接入桥的 WebView。Android 要求系统 WebView 支持 `WEB_MESSAGE_LISTENER`；Windows 和 Android 的内置演示已接入各自的桥，iOS/Mac Catalyst 的内置 HybridWebView 演示尚未接入桥。普通浏览器、本机演示服务器没有原生能力。可部署网页到可访问的站点或配置本地文件；`file:///` 的实际可用性需按设备测试。

## 安全与发布前须知

**当前原生桥不限制网页来源**。已接桥 WebView 的任意来源主页面可请求设备能力和调整应用外观；HTTP 可被篡改，恶意页面或 XSS 可调用桥。只加载可信内容，优先使用 HTTPS；生产部署应根据实际威胁模型另行设计来源隔离与授权。桥检查主框架、活动页面和导航生命周期；朗读、扫码、提醒、打印另使用文档会话挑战，但这些机制不把不可信页面变成可信页面。打印及提醒须用户确认。不要把敏感业务数据、证书或签名密码放进网页或仓库。

上架前需核验应用名称及标识、配置签名和商店身份，并准备审核材料、隐私政策、第三方依赖许可、权限及设备测试；商店是否接受由审核决定。Android 构建有重复原生库警告，发布包需进一步验证。TCP 小票打印不加密，避免直接暴露公网，使用可信网络或 VPN。

## 接入方式

将 `web/shell-sdk/shell-sdk.mjs` 与网页一起部署，并从你的路径导入。`ShellClient` 自动选择平台通道，方法返回 Promise；每个参数值必须是字符串。先查询能力并处理不可用及失败，页面离开时释放。不要把结果直接作为 HTML 插入。

```html
<pre id="status"></pre>
<script type="module">
import { ShellClient } from './shell-sdk.mjs'; // 根据实际部署路径调整
const client = new ShellClient();
const status = document.querySelector('#status');
try {
  const { platform, features } = await client.call('getapis');
  status.textContent = `${platform}: ${features.join(', ')}`;
  if (features.includes('theme')) {
    await client.call('theme', { parameters: { mode: 'dark' } });
  }
} catch (error) {
  status.textContent = `原生接口不可用或调用失败: ${error.message}`;
}
window.addEventListener('pagehide', () => client.dispose(), { once: true });
</script>
```

如果页面通过浏览器前进/后退缓存恢复，应在 `pageshow` 的 `event.persisted` 为真时创建新客户端并重新查询能力；完整模式见 `web/demo/scan.html`。每次 `ShellClient.call(protocol, { payload, parameters, timeoutMs })` 默认超时 15 秒，扫码、朗读、打印和提醒建议按需延长；超时不代表设备操作一定没有执行。`dispose()` 取消尚未完成的 Promise。SDK 自动生成请求 ID、编码参数及处理敏感操作的会话挑战；不要手工提供 `requestId`，敏感操作不要手工提供 `session`。

Promise 成功返回 `data`；失败抛出 `NativeBridgeError`，`code` 如 `unavailable`、`timeout`、`disposed`、`invalid_request`、`transport_error`、`native_error`。通道结果也触发 `mauih5shell:native-result` 事件，`event.detail` 包含 `protocol`、`requestId`、`ok`、`data`、`error`（敏感操作还包含 `session`）。原始消息为 `protocol://<编码的payload>?requestId=...`，上限 8192 字符；建议使用 SDK，而不是自行处理不同平台的 reply 和挑战。

## API 参考

所有示例使用上述 `client`，只在 `features` 包含对应名称时调用。除能力和设备查询外，以下请求会校验参数并拒绝未知字段；UI 操作可能被用户取消或因导航失效。

### 能力与设备信息

```javascript
const capabilities = await client.call('getapis');
// { protocolVersion: 1, platform: 'Android', features: [...] }
const info = await client.call('deviceinfo');
// { platform, osVersion, appVersion, appBuild }
```

不采集设备唯一标识；版本具体格式由平台提供。

### 扫码与朗读

```javascript
const scan = await client.call('scan', { timeoutMs: 120000 });
// { value: '...', source: 'Camera' 或 'KeyboardOrManual' }
await client.call('tts', { payload: '你好', parameters: { voice: 'zh' }, timeoutMs: 120000 });
// { text: '你好', voice: 'zh' }
```

扫码由用户操作相机或输入，最多 4096 字符；取消时返回错误。网页扫码结果只是文本，不会自动执行配置命令。朗读文本非空、最多 1000 字符；`voice` 可省略，否则按系统语言前缀匹配，最多 64 字符，不可用时返回错误。系统权限、语音安装状态以及设备实际能力会影响结果。

### 提醒（Android、iOS）

```javascript
const reminder = await client.call('reminder', {
  payload: 'schedule',
  parameters: { time: '2027-12-01T10:30', message: '检查订单' },
  timeoutMs: 120000
});
// { id, notifyTime }
```

`time` 是设备本地时区的 `yyyy-MM-ddTHH:mm` 未来时间；不存在或有歧义的夏令时时刻会被拒绝。内容非空、不含控制字符、最多 500 字符。需要用户确认及通知权限；成功表示已提交系统，不保证通知必定显示。

### 小票打印

```javascript
const job = { text: 'ORDER 123\nTOTAL 2.00', barcode: 'ORDER123', qr: 'ORDER123', cut: true };
const result = await client.call('print', {
  payload: JSON.stringify(job), parameters: { format: 'structured-v1' }, timeoutMs: 120000
});
// { sent: true }; Android BLE 使用协议名 printble，参数相同
```

也可省略 `format` 并将纯文本放入 `payload`。文本只接受可打印 ASCII 和换行，非空且最多 4096 字符；结构化 JSON 总长度也不能超过 4096，字段仅 `text`（必填）、`barcode`（可选 Code 128，可打印 ASCII、1–120 字符）、`qr`（可选，非空且最多 1273 UTF-8 字节）、`cut`（可选布尔）。原生端生成 ESC/POS，网页不能发送原始指令。用户选择并确认目标：网络打印由 Windows/Android 支持，BLE 由 Android 支持，需选择带响应写入特征。`sent` 不等于已出纸；失败或超时可能已部分发送，重试前检查打印机。实际输出、扫码和切纸依设备而异。

### 原生主题

```javascript
await client.call('theme', { parameters: { mode: 'dark' } }); // 'light' / 'dark' / 'system'
```

成功返回 `"ok"`；必须提供小写 `mode`，没有 payload 或其他参数。`system` 恢复跟随设备主题。该设置只影响本次运行中的 MAUI 原生界面及默认工具栏，不改变网页自身 CSS 或启动画面，也不持久化；网页需要在加载和自己的主题切换时调用，并自行更新 CSS。工具栏若通过 `toolbar` 自定义颜色则保留该颜色；用空参数调用 `toolbar` 恢复默认颜色随主题变化。页面切换不自动重置主题。内置演示首页在有桥的平台同步网页及原生主题；尚未接桥的 Apple 内置演示只能切换网页外观。

### 工具栏外观

```javascript
await client.call('toolbar', { parameters: {
  background: '#102A43', foreground: '#FFFFFF', idleOpacity: '0.65',
  buttonWidth: '110', buttonHeight: '44', collapseDelayMs: '5000'
}});
```

成功返回 `"ok"`。颜色为 `#RRGGBB`；`idleOpacity` 为 0.3–1；宽 88–200、高 44–100（设备无关单位）；延迟 1000–30000 毫秒的整数。所有参数都是字符串；每次调用中省略的字段恢复默认值，空参数恢复全部默认值。无效输入不会应用，工具入口不能隐藏。外观仅在当前应用运行期间生效；位置单独保存在本机。

## 原生工具栏扫码命令

以下仅由原生工具栏的扫码入口识别，均需用户确认；未知命令不执行：

- `mauih5shell://set-home?url=https%3A%2F%2Fexample.com%2F`：设置首页，URL 必须编码，也支持本地 `file:///`。
- `mauih5shell://open-home`：打开首页。
- `mauih5shell://refresh`：刷新当前页面。

## 授权与第三方内容

本项目以 MIT 或 Apache-2.0 双许可发布，可任选其一；包括商业使用，免费且无需申请，但须遵守所选许可证的分发条件。详见 [MIT](../LICENSE-MIT) 和 [Apache-2.0](../LICENSE-APACHE)。字体、插件及其他第三方依赖可能有各自许可证，发行前应单独核查，项目许可证不替代它们的授权。
