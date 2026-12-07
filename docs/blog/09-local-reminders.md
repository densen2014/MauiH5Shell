# 第 9 篇：给应用添加本地提醒

交班前检查设备，或者提醒操作员处理任务，可以先从一条本机提醒开始。本章参考 FichUp 使用 `Plugin.LocalNotification`，实现由用户在原生页面设置和取消的一次性提醒。

本章只使用一个固定通知 ID：重新设置针对同一条提醒；不是多提醒管理器，也没有 `reminder://` H5 接口。通知是交给操作系统调度，不是云同步或准时送达的保证。

## 1. 注册插件和权限

项目引用：

```xml
<PackageReference Include="Plugin.LocalNotification" Version="14.1.1" />
```

应用启动时仅在 Android 和 iOS 调用 `UseLocalNotification()`。Android 清单声明通知、开机接收及唤醒相关权限。实际创建前检查通知开关，并在需要时请求权限；Windows 和 Mac Catalyst 当前明确提示不支持，不声称已实现。

## 2. 创建提醒页面

`ReminderPage.xaml` 使用日期、时间和内容输入框，提供设置、取消和关闭按钮。主页用户主动点击“提醒”才打开页面。页面中的按钮和提示支持中文、英语及西班牙语。

日期和时间表示当前设备的当地墙上时间。夏令时切换时，有些时间不存在，另一些时间会出现两次：核心库的 `ReminderValidation.TryGetTime` 拒绝这两类时间，并要求选定时刻晚于当前时刻。

```csharp
var wallTime = DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified);
if (zone.IsInvalidTime(wallTime) || zone.IsAmbiguousTime(wallTime))
{
    return false;
}

var candidate = new DateTimeOffset(wallTime, zone.GetUtcOffset(wallTime));
if (candidate <= now)
{
    return false;
}
```

内容必须非空且不超过 500 字符。校验放在核心库，方便脱离设备测试。

## 3. 请求权限并调度

`ReminderPage.xaml.cs` 在参数通过后检查通知权限，再提交一次性请求：

```csharp
if (!await service.AreNotificationsEnabled() &&
    !await service.RequestNotificationPermission())
{
    // 告知用户权限未授予
    return;
}

var shown = await service.Show(new NotificationRequest
{
    NotificationId = NotificationId,
    Title = Title,
    Description = message,
    Schedule = new NotificationRequestSchedule { NotifyTime = notifyTime }
});
if (!shown)
{
    throw new InvalidOperationException("The notification scheduler rejected the request.");
}
```

成功提示用“已提交系统”，不表示通知一定送达。取消只针对本章固定 ID，不调用 FichUp 的 `CancelAll()`，避免取消应用其他通知。调度和取消按钮在请求执行期间禁用，避免相互竞争。

## 4. 后续如何扩展

FichUp 还支持按 ID 创建、列表以及每日、每周、每月重复；本章没有实现这些操作。扩展时需要明确 ID 归属、持久化、部分失败、重启恢复、重复规则、时区变更和夏令时行为。不要把每日当地时间简单当作固定的 24 小时间隔。

## 5. 验证

核心测试覆盖未来时间、空内容、长度，以及夏令时不存在和重复的时间。设备上还需要检查首次授权、拒绝、重新设置、取消、重启、通知设置和省电策略；同时核对目标平台对定时通知的实际限制。

下一篇把小票内容转换成打印机能够理解的字节。

[返回系列总序](00-foreword.md)
