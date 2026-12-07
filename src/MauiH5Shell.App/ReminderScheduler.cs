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
