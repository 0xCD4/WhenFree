using WhenFree.Core.FileSystem;
using WhenFree.Core.Logging;
using WhenFree.Core.Models;
using WhenFree.Core.Persistence;
using WhenFree.Core.Worker;

namespace WhenFree.App.Infrastructure;

internal sealed class WorkerHost(IQueueStore store, JsonSettingsStore settingsStore, OperationQueueService queue,
    NotificationService notifications, MiniLog log) : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _wake = new(0, 1);
    private readonly OperationProcessor _processor = new(new WindowsFileOperations());
    private Task? _loop;

    public void Start()
    {
        queue.Changed += OnQueueChanged;
        _loop = Task.Run(RunAsync);
    }

    public void Wake() { if (_wake.CurrentCount == 0) _wake.Release(); }

    private async Task RunAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            var settings = await settingsStore.LoadAsync(_stop.Token);
            var operations = await store.GetAllAsync(_stop.Token);
            var nextWait = TimeSpan.FromSeconds(settings.CheckIntervalSeconds);

            foreach (var operation in operations.Where(x => x.Status == OperationStatus.Waiting))
            {
                var result = _processor.Process(operation, settings);
                if (result.Changed)
                {
                    await store.SaveAsync(result.Operation, _stop.Token);
                    log.Write(result.Operation, result.Operation.Status.ToString());
                    if (settings.ShowNotifications && result.Operation.Status is OperationStatus.Completed or OperationStatus.Failed)
                        notifications.Show(result.Operation);
                    queue.NotifyChanged();
                }

                if (result.Operation.Status == OperationStatus.Waiting && result.Operation.NextAttemptAt is { } due)
                    nextWait = TimeSpan.FromMilliseconds(Math.Max(100, Math.Min(nextWait.TotalMilliseconds, (due - DateTimeOffset.UtcNow).TotalMilliseconds)));
            }

            try { await _wake.WaitAsync(nextWait, _stop.Token); }
            catch (OperationCanceledException) { break; }
        }
    }

    private void OnQueueChanged(object? sender, EventArgs e) => Wake();

    public void Dispose()
    {
        queue.Changed -= OnQueueChanged;
        _stop.Cancel();
        _wake.Dispose();
        _stop.Dispose();
    }
}
