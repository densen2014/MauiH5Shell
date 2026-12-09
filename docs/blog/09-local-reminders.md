# 第 9 篇：给应用添加本地提醒

上一章通过系统语音提供即时提示。交班前检查设备，或者提醒操作员处理任务，则可以从本机提醒开始。本章使用 `Plugin.LocalNotification`，实现由用户在原生页面添加、查看和取消的一次性提醒。

本章支持多条一次性提醒，并在 Android/iOS 提供需用户确认的 `reminder://schedule`；没有重复规则。通知交给操作系统调度，不是云同步或准时送达的保证。

## 1. 注册插件和权限

项目引用：

```xml
<PackageReference Include="Plugin.LocalNotification" Version="14.1.1" />
```

应用启动时仅在 Android 和 iOS 调用 `UseLocalNotification()`。Android 清单声明通知、开机接收及唤醒相关权限。实际创建前检查通知开关，并在需要时请求权限；Windows 和 Mac Catalyst 当前明确提示不支持，不声称已实现。

## 2. 创建提醒页面

`ReminderPage.xaml` 使用日期、时间和内容输入框，并提供待发送提醒选择、刷新、取消和关闭按钮。主页用户主动点击“提醒”才打开页面。页面中的按钮和提示支持中文、英语及西班牙语。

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

`ReminderValidation.cs` 的完整实现：

```csharp
namespace MauiH5Shell.Core.Reminders;

public static class ReminderValidation
{
    public static bool TryGetTime(DateTime localTime, DateTimeOffset now, TimeZoneInfo zone, out DateTimeOffset result)
    {
        result = default;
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

        result = candidate;
        return true;
    }

    public static bool IsValidMessage(string? text)
    {
        return !string.IsNullOrWhiteSpace(text) && text.Length <= 500;
    }
}
```

## 3. 请求权限并调度

`ReminderPage.xaml.cs` 与网页桥共用 `ReminderScheduler`：它检查通知权限，读取插件的待发送及已送达通知列表，避开已使用 ID，再提交一次性请求：

```csharp
if (!await service.AreNotificationsEnabled() &&
    !await service.RequestNotificationPermission())
{
    // 告知用户权限未授予
    return;
}

var scheduled = await service.GetPendingNotificationList();
var delivered = await service.GetDeliveredNotificationList();
var id = ReminderIds.Allocate(scheduled.Concat(delivered)
    .Select(item => item.NotificationId));
var shown = await service.Show(new NotificationRequest
{
    NotificationId = id,
    Title = Title,
    Description = message,
    Schedule = new NotificationRequestSchedule { NotifyTime = notifyTime }
});
if (!shown)
{
    throw new InvalidOperationException("The notification scheduler rejected the request.");
}
```

新提醒使用保留范围 `1000000–1009999`，列表也包含旧版固定 ID `1001`，便于取消旧提醒。其他应用模块应避免占用该范围；ID 分配检查插件能够列出的待发送和已送达通知，但不能发现绕过插件直接创建的通知。应用内部操作通过共享信号量串行化。

`ReminderIds.cs` 定义分配规则：

```csharp
namespace MauiH5Shell.Core.Reminders;

public static class ReminderIds
{
    public const int LegacyId = 1001;
    public const int FirstId = 1_000_000;
    public const int LastId = 1_009_999;

    public static bool IsOwned(int id)
    {
        return id == LegacyId || id is >= FirstId and <= LastId;
    }

    public static int Allocate(IEnumerable<int> occupiedIds)
    {
        ArgumentNullException.ThrowIfNull(occupiedIds);
        var occupied = occupiedIds.ToHashSet();
        for (var id = FirstId; id <= LastId; id++)
        {
            if (!occupied.Contains(id))
            {
                return id;
            }
        }

        throw new InvalidOperationException("No reminder identifiers are available.");
    }
}
```

成功提示用“已提交系统”，不表示通知一定送达。取消前重新检查所选 ID 仍待发送，且检查插件返回值；不调用 `CancelAll()`。调度成功后如果刷新列表失败，界面提示读取失败，不把已提交的提醒误报为未提交；遇到不确定状态应先刷新或查看系统通知，避免重复创建。

`ReminderScheduler.cs` 的完整实现：

```csharp
#if ANDROID || IOS
using MauiH5Shell.Core.Reminders;
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models;

namespace MauiH5Shell.App;

internal static class ReminderScheduler
{
    internal static readonly SemaphoreSlim Gate = new(1, 1);

    internal static async Task<int> ScheduleAsync(string title, string message, DateTimeOffset notifyTime, Func<bool> maySubmit)
    {
        await Gate.WaitAsync();
        try
        {
            if (!maySubmit())
            {
                throw new OperationCanceledException("The document changed.");
            }

            var service = LocalNotificationCenter.Current;
            if (!await service.AreNotificationsEnabled() && !await service.RequestNotificationPermission())
            {
                throw new PermissionException("Notification permission was not granted.");
            }

            var scheduled = await service.GetPendingNotificationList();
            var delivered = await service.GetDeliveredNotificationList();
            var id = ReminderIds.Allocate(scheduled.Concat(delivered).Select(item => item.NotificationId));
            if (!maySubmit())
            {
                throw new OperationCanceledException("The document changed.");
            }
            if (notifyTime <= DateTimeOffset.Now)
            {
                throw new InvalidOperationException("The reminder time is no longer in the future.");
            }

            if (!await service.Show(new NotificationRequest
            {
                NotificationId = id,
                Title = title,
                Description = message,
                Schedule = new NotificationRequestSchedule { NotifyTime = notifyTime }
            }))
            {
                throw new InvalidOperationException("The notification scheduler rejected the request.");
            }
            return id;
        }
        finally
        {
            Gate.Release();
        }
    }
}
#endif
```

## 4. 从网页创建一次性提醒

网页先检查能力，然后提供本机当地时间和内容：

```javascript
const capabilities = await client.call("getapis");
if (capabilities.features.includes("reminder")) {
  const result = await client.call("reminder", {
    payload: "schedule",
    parameters: { time: "2030-01-02T09:30", message: "检查设备" },
    timeoutMs: 120000
  });
  console.log(result.id, result.notifyTime);
}
```

完整页面见 `web/demo/reminder.html`。时间使用 `yyyy-MM-ddTHH:mm`、不带时区的设备当地墙上时间；内容不超过 500 字符，不能包含控制字符。桥接使用一次性挑战并显示原生确认框，确认后重新检查文档、时间与时区，再检查权限和提交。取消或拒绝权限返回错误。原生及网页入口共用 ID 分配锁；网页暂不支持指定 ID、列出、修改、取消或重复，已创建的提醒可在原生提醒页管理。提交系统后即使网页超时或导航也可能已生效，重试前应先检查原生列表。

## 5. 后续如何扩展

本章没有实现 H5 按 ID 创建以及每日、每周、每月重复。扩展时需要明确 ID 归属、部分失败、重启恢复、重复规则、时区变更和夏令时行为。不要把每日当地时间简单当作固定的 24 小时间隔。待发送列表使用插件提供的存储与系统查询，不是跨设备同步。

## 6. 验证

核心测试覆盖未来时间、空内容、长度、ID 分配及耗尽，以及夏令时不存在和重复的时间。设备上还需要检查首次授权、拒绝、多条提醒、取消、重启、通知设置和省电策略；同时核对目标平台对定时通知的实际限制。

下一篇把小票内容转换成打印机能够理解的字节。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
