using System.Diagnostics;
using System.IO.Pipes;
using WhenFree.Core.FileSystem;
using WhenFree.Core.Logging;
using WhenFree.Core.Models;
using WhenFree.Core.Queue;
using WhenFree.Core.Worker;

namespace WhenFree.App;

internal sealed class TrayAppContext : ApplicationContext
{
    private readonly MiniLog _log;
    private readonly JsonQueueStore _store;
    private readonly WorkerHost _worker;
    private readonly NotifyIcon _tray;
    private readonly Form _marshalForm;
    private readonly FileSystemWatcher _watcher;
    private readonly ToolStripMenuItem _statusItem;
    private readonly CancellationTokenSource _cts = new();
    private MainForm? _mainForm;

    public TrayAppContext(MiniLog log)
    {
        _log = log;

        // Hidden, never-shown form used only to marshal worker events onto the UI thread.
        _marshalForm = new Form { ShowInTaskbar = false, Opacity = 0 };
        _ = _marshalForm.Handle;

        _store = new JsonQueueStore(AppPaths.QueueDirectory);
        var processor = new JobProcessor(new RealFileOperations(), new RetryPolicy());
        _worker = new WorkerHost(_store, processor, log);
        _worker.JobFinished += OnJobFinished;
        _worker.PendingCountChanged += OnPendingCountChanged;

        _statusItem = new ToolStripMenuItem("No pending operations") { Enabled = false };
        var startupItem = new ToolStripMenuItem("Start with Windows")
        {
            CheckOnClick = true,
            Checked = StartupManager.IsEnabled(),
        };
        startupItem.CheckedChanged += (_, _) =>
        {
            if (startupItem.Checked) StartupManager.Enable();
            else StartupManager.Disable();
        };

        var menu = new ContextMenuStrip();
        var openItem = new ToolStripMenuItem("Open WhenFree", null, (_, _) => ShowMainForm());
        openItem.Font = new Font(openItem.Font, FontStyle.Bold);
        menu.Items.Add(openItem);
        menu.Items.Add(_statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(startupItem);
        menu.Items.Add(new ToolStripMenuItem("Open data folder", null,
            (_, _) => Process.Start(new ProcessStartInfo("explorer.exe", $"\"{AppPaths.Root}\"")
            {
                UseShellExecute = true,
            })));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Exit", null, (_, _) => ExitApp()));

        _tray = new NotifyIcon
        {
            Icon = TrayIconFactory.Create(),
            Text = "WhenFree",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _tray.DoubleClick += (_, _) => ShowMainForm();

        // The enqueue process writes job files via temp + rename, so watch
        // both Created and Renamed. Waking spuriously is cheap and harmless.
        _watcher = new FileSystemWatcher(AppPaths.QueueDirectory, "*.json");
        _watcher.Created += (_, _) => _worker.Wake();
        _watcher.Renamed += (_, _) => _worker.Wake();
        _watcher.EnableRaisingEvents = true;

        _worker.Start(_cts.Token);
        _ = Task.Run(() => RunPipeServerAsync(_cts.Token));
    }

    private void OnJobFinished(QueuedJob job, JobOutcome outcome) => InvokeOnUi(() =>
    {
        string name = Path.GetFileName(job.Source.TrimEnd('\\'));
        if (outcome.Kind == OutcomeKind.Completed)
        {
            string text = job.Operation switch
            {
                JobOperation.Delete => $"Deleted {name}",
                JobOperation.Move => $"Moved {name} to {Path.GetDirectoryName(job.Destination!)}",
                JobOperation.Rename => $"Renamed {name} to {Path.GetFileName(job.Destination!)}",
                _ => $"Finished {name}",
            };
            _tray.ShowBalloonTip(5000, "WhenFree", text, ToolTipIcon.Info);
        }
        else
        {
            string verb = job.Operation.ToString().ToLowerInvariant();
            _tray.ShowBalloonTip(8000, "WhenFree",
                $"Could not {verb} {name}: {outcome.Message}", ToolTipIcon.Warning);
        }
    });

    private void OnPendingCountChanged(int count) => InvokeOnUi(() =>
    {
        _statusItem.Text = count switch
        {
            0 => "No pending operations",
            1 => "1 pending operation",
            _ => $"{count} pending operations",
        };
        _tray.Text = count == 0 ? "WhenFree" : $"WhenFree — {count} pending";
    });

    private void InvokeOnUi(Action action)
    {
        try
        {
            if (_marshalForm.InvokeRequired) _marshalForm.BeginInvoke(action);
            else action();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task RunPipeServerAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    Program.PipeName, PipeDirection.In, maxNumberOfServerInstances: 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await server.WaitForConnectionAsync(token);
                var buffer = new byte[1];
                int read = await server.ReadAsync(buffer, token);
                if (read > 0 && buffer[0] == Program.ShowWindowSignal)
                    InvokeOnUi(ShowMainForm);
                _worker.Wake();
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.Warn("Pipe server: " + ex.Message);
                try
                {
                    await Task.Delay(1000, token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    public void ShowMainForm()
    {
        if (_mainForm is null || _mainForm.IsDisposed)
            _mainForm = new MainForm(_store, _worker);
        _mainForm.Show();
        if (_mainForm.WindowState == FormWindowState.Minimized)
            _mainForm.WindowState = FormWindowState.Normal;
        _mainForm.Activate();
    }

    private void ExitApp()
    {
        _cts.Cancel();
        _watcher.EnableRaisingEvents = false;
        _tray.Visible = false;
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cts.Cancel();
            _watcher.Dispose();
            _tray.Dispose();
            _mainForm?.Dispose();
            _marshalForm.Dispose();
            _cts.Dispose();
        }
        base.Dispose(disposing);
    }
}
