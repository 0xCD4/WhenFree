using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using WhenFree.Core.Models;

namespace WhenFree.App.Infrastructure;

internal sealed class NotificationService
{
    private bool _registered;
    public event Action? Activated;

    public void Register()
    {
        try
        {
            AppNotificationManager.Default.NotificationInvoked += (_, _) => Activated?.Invoke();
            AppNotificationManager.Default.Register();
            _registered = true;
        }
        catch { _registered = false; }
    }

    public void Unregister()
    {
        if (_registered) AppNotificationManager.Default.Unregister();
    }

    public void Show(QueuedOperation operation)
    {
        if (!_registered) return;
        var title = operation.Status == OperationStatus.Completed ? $"{operation.Operation} completed" : "Operation failed";
        var detail = operation.Status == OperationStatus.Completed ? operation.Source : operation.LastError ?? operation.Source;
        var notification = new AppNotificationBuilder()
            .AddArgument("operationId", operation.Id.ToString("D"))
            .AddText("WhenFree")
            .AddText(title)
            .AddText(detail)
            .BuildNotification();
        AppNotificationManager.Default.Show(notification);
    }
}
