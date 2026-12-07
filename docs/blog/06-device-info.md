# 第 6 篇：从设备信息完成第一次调用

## 先做一项简单能力

在接相机之前，先让 H5 询问：“我运行在哪个平台？这个壳支持什么？” 设备信息不需要连接外设，适合用来检验第五篇设计的请求与响应链路。

下面是建议的协议；当前工程尚未实现桥接，示例用于说明接下来要建立的接口。

## 1. 先查能力，再调用功能

网页发出 `capabilities.get`，原生端根据当前平台和已注册处理器返回：

```json
{
  "version": 1,
  "requestId": "cap-001",
  "ok": true,
  "data": {
    "platform": "Android",
    "features": ["device.info"]
  },
  "error": null
}
```

能力列表只列出当前构建实际注册的功能，不能把计划中的扫码或打印提前标为可用。是否已授权、是否连接硬件，必要时应通过单独的状态查询获得。

## 2. 用 MAUI Essentials 读取基础信息

下面的代码展示原生端获取信息的方式，不需要相机或蓝牙权限：

```csharp
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices;

var info = new
{
    platform = DeviceInfo.Current.Platform.ToString(),
    osVersion = DeviceInfo.Current.VersionString,
    appVersion = AppInfo.Current.VersionString,
    appBuild = AppInfo.Current.BuildString
};
```

`osVersion` 是系统版本，`appVersion` 是应用版本，二者不能混用。不要为了演示而采集设备唯一标识、通讯录或精确位置。

## 3. 请求如何走完一圈

```text
网页生成 requestId
    ↓
平台桥接验证调用来源
    ↓
白名单找到 device.info
    ↓
读取设备与应用信息
    ↓
按 requestId 返回结果
```

网页应先注册结果接收器，再发送请求，并对超时、页面关闭或能力不存在进行处理。不同请求允许并发时，不能把所有响应都交给同一个全局变量。

## 4. 体验与测试

在演示页增加“获取设备信息”按钮，展示平台、系统版本和应用版本。普通浏览器里没有原生桥时，应提示当前环境不支持，而不是抛出未捕获异常。

测试时覆盖：支持与不支持的能力、错误方法名、重复 `requestId`、页面跳转后迟到的结果，以及同源和非同源页面。设备信息只是起点；下一篇开始使用相机权限。

[返回系列总序](00-foreword.md)
