using System.Globalization;
using MauiH5Shell.Core.Reminders;
#if ANDROID || IOS
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models;
#endif

namespace MauiH5Shell.App;

public partial class ReminderPage : ContentPage
{
    private const int NotificationId = 1001;
    private readonly string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    public ReminderPage()
    {
        InitializeComponent();
        Title = Text("提醒", "Recordatorio", "Reminder");
        DateLabel.Text = Text("日期", "Fecha", "Date");
        TimeLabel.Text = Text("时间", "Hora", "Time");
        MessageLabel.Text = Text("内容", "Mensaje", "Message");
        ScheduleButton.Text = Text("设置提醒", "Programar", "Schedule");
        CancelReminderButton.Text = Text("取消提醒", "Cancelar recordatorio", "Cancel reminder");
        CloseButton.Text = Text("关闭", "Cerrar", "Close");
        var initialTime = DateTime.Now.AddMinutes(5);
        ReminderDate.Date = initialTime.Date;
        ReminderTime.Time = initialTime.TimeOfDay;
    }

    private async void OnScheduleClicked(object? sender, EventArgs e)
    {
        var message = MessageEntry.Text;
        var date = ReminderDate.Date;
        var time = ReminderTime.Time;
        if (!ReminderValidation.IsValidMessage(message) ||
            date is null || time is null ||
            !ReminderValidation.TryGetTime(date.Value.Date.Add(time.Value), DateTimeOffset.Now, TimeZoneInfo.Local, out var notifyTime))
        {
            await DisplayAlertAsync(Title, Text("请输入内容并选择有效的未来时间。", "Introduzca un mensaje y una hora futura válida.", "Enter a message and a valid future time."), "OK");
            return;
        }

        ScheduleButton.IsEnabled = false;
        CancelReminderButton.IsEnabled = false;
        try
        {
#if ANDROID || IOS
            var service = LocalNotificationCenter.Current;
            if (!await service.AreNotificationsEnabled() && !await service.RequestNotificationPermission())
            {
                await DisplayAlertAsync(Title, Text("通知权限未授予。", "No se ha concedido permiso para notificaciones.", "Notification permission was not granted."), "OK");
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

            await DisplayAlertAsync(Title, Text("提醒已提交系统。", "Recordatorio enviado al sistema.", "Reminder submitted to the system."), "OK");
#else
            await DisplayAlertAsync(Title, Text("此平台暂不支持提醒。", "Los recordatorios no están disponibles en esta plataforma.", "Reminders are not available on this platform."), "OK");
#endif
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(Title, Text("设置提醒失败。", "No se pudo programar el recordatorio.", "Could not schedule the reminder."), "OK");
        }
        finally
        {
            ScheduleButton.IsEnabled = true;
            CancelReminderButton.IsEnabled = true;
        }
    }

    private async void OnCancelReminderClicked(object? sender, EventArgs e)
    {
        ScheduleButton.IsEnabled = false;
        CancelReminderButton.IsEnabled = false;
        try
        {
#if ANDROID || IOS
            LocalNotificationCenter.Current.Cancel(NotificationId);
            await DisplayAlertAsync(Title, Text("已取消提醒。", "Recordatorio cancelado.", "Reminder cancelled."), "OK");
#else
            await DisplayAlertAsync(Title, Text("此平台暂不支持提醒。", "Los recordatorios no están disponibles en esta plataforma.", "Reminders are not available on this platform."), "OK");
#endif
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(Title, Text("取消提醒失败。", "No se pudo cancelar el recordatorio.", "Could not cancel the reminder."), "OK");
        }
        finally
        {
            ScheduleButton.IsEnabled = true;
            CancelReminderButton.IsEnabled = true;
        }
    }

    private async void OnCloseClicked(object? sender, EventArgs e)
    {
        try
        {
            await Navigation.PopModalAsync();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(Title, Text("无法关闭页面。", "No se pudo cerrar la página.", "Could not close the page."), "OK");
        }
    }

    private string Text(string chinese, string spanish, string english)
    {
        return language switch
        {
            "zh" => chinese,
            "es" => spanish,
            _ => english
        };
    }
}
