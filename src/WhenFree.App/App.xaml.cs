using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using WhenFree.App.Infrastructure;
using WhenFree.Core.Logging;
using WhenFree.Core.Models;
using WhenFree.Core.Persistence;

namespace WhenFree.App;

public partial class App : Application
{
    private readonly JsonQueueStore _store = new(AppPaths.Queue);
    private readonly JsonSettingsStore _settingsStore = new(AppPaths.Settings);
    private readonly NotificationService _notifications = new();
    private readonly DispatcherQueue _dispatcher;
    private MainWindow? _window;
    private WorkerHost? _worker;
    private AppInstance? _instance;

    internal OperationQueueService Queue { get; }
    internal JsonSettingsStore SettingsStore => _settingsStore;

    public App()
    {
        AppTrace.Write("constructor-enter");
        InitializeComponent();
        _dispatcher = DispatcherQueue.GetForCurrentThread();
        DebugSettings.XamlResourceReferenceFailed += (_, e) => AppTrace.Write($"xaml-resource-failed {e.Message}");
        DebugSettings.BindingFailed += (_, e) => AppTrace.Write($"binding-failed {e.Message}");
        AppTrace.Write("constructed");
        Queue = new OperationQueueService(_store);
        _notifications.Activated += () => _dispatcher.TryEnqueue(() => ShowMainWindow());
        UnhandledException += (_, e) => { AppTrace.Write("unhandled", e.Exception); e.Handled = true; };
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        AppTrace.Write("launch-start");
        var current = AppInstance.GetCurrent();
        _instance = AppInstance.FindOrRegisterForKey("WhenFree.Main");
        if (!_instance.IsCurrent)
        {
            AppTrace.Write("redirect-secondary");
            var secondaryCommand = Environment.GetCommandLineArgs().Skip(1).ToArray();
            if (secondaryCommand.Length > 0) ActivationInbox.Write(secondaryCommand);
            await _instance.RedirectActivationToAsync(current.GetActivatedEventArgs());
            Exit();
            return;
        }

        _instance.Activated += (_, _) => _dispatcher.TryEnqueue(async () => await HandleRedirectedActivationAsync());

        _notifications.Register();
        _worker = new WorkerHost(_store, _settingsStore, Queue, _notifications, new MiniLog(AppPaths.Log));
        _worker.Start();
        foreach (var pendingCommand in ActivationInbox.Drain()) await HandleCommandAsync(pendingCommand);
        await HandleCommandAsync(Environment.GetCommandLineArgs().Skip(1).ToArray());
    }

    private async Task HandleRedirectedActivationAsync()
    {
        var pending = ActivationInbox.Drain();
        if (pending.Count == 0) { await HandleCommandAsync([]); return; }
        foreach (var command in pending) await HandleCommandAsync(command);
    }

    private async Task HandleCommandAsync(string[] command)
    {
        var showWindow = !command.Contains("--background", StringComparer.OrdinalIgnoreCase);
        if (command.Length >= 3 && command[0].Equals("--enqueue", StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse<OperationType>(command[1], true, out var type))
                await Queue.EnqueueAsync(type, command[2], command.ElementAtOrDefault(3));
            showWindow = false;
        }

        if (command.Length >= 2 && command[0].Equals("--pick-move", StringComparison.OrdinalIgnoreCase))
        {
            EnsureWindow();
            _window!.ShowWindow();
            await _window.PromptMoveAsync(command[1]);
            showWindow = true;
        }
        else if (command.Length >= 2 && command[0].Equals("--pick-rename", StringComparison.OrdinalIgnoreCase))
        {
            EnsureWindow();
            _window!.ShowWindow();
            await _window.PromptRenameAsync(command[1]);
            showWindow = true;
        }

        EnsureWindow();
        if (showWindow) { AppTrace.Write("show-main"); _window!.ShowWindow(); }
        else { AppTrace.Write("hide-main"); _window!.HideWindow(); }
    }

    internal void ShowMainWindow(bool settings = false)
    {
        EnsureWindow();
        _window!.ShowWindow();
        if (settings) _window.ShowSettings();
    }

    internal void ExitCompletely()
    {
        _worker?.Dispose();
        _notifications.Unregister();
        Exit();
    }

    private void EnsureWindow() => _window ??= new MainWindow(this);
}
