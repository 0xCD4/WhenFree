using System.IO.Pipes;
using WhenFree.Core.Logging;

namespace WhenFree.App;

internal static class Program
{
    public const string PipeName = "WhenFree.Wake";
    public const byte WakeSignal = 1;
    public const byte ShowWindowSignal = 2;
    private const string MutexName = @"Local\WhenFree.SingleInstance";

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.SystemAware);

        var log = new MiniLog(AppPaths.LogFile);
        try
        {
            return Dispatch(args, log);
        }
        catch (Exception ex)
        {
            log.Error("Fatal: " + ex);
            return 1;
        }
    }

    private static int Dispatch(string[] args, MiniLog log)
    {
        // A plain launch (Start menu, double-clicking the exe) opens the window;
        // "background" is used by autostart and the context menu so nothing pops up.
        if (args.Length == 0)
            return RunTray(log, showWindow: true);

        switch (args[0].ToLowerInvariant())
        {
            case "background":
                return RunTray(log, showWindow: false);
            case "delete":
                return Enqueue.Delete(RequirePath(args), log);
            case "move":
                return Enqueue.MoveWithDialog(RequirePath(args), log);
            case "rename":
                return Enqueue.RenameWithDialog(RequirePath(args), log);
            case "install-menu":
                ContextMenuInstaller.Install();
                return 0;
            case "uninstall-menu":
                ContextMenuInstaller.Uninstall();
                return 0;
            case "enable-startup":
                StartupManager.Enable();
                return 0;
            case "disable-startup":
                StartupManager.Disable();
                return 0;
            default:
                MessageBox.Show($"Unknown command: {args[0]}", "WhenFree",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 2;
        }
    }

    private static string RequirePath(string[] args)
    {
        if (args.Length < 2 || string.IsNullOrWhiteSpace(args[1]))
            throw new ArgumentException("Missing path argument.");
        return Path.GetFullPath(args[1].Trim());
    }

    private static int RunTray(MiniLog log, bool showWindow)
    {
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // Already running — ask the existing instance to show its window.
            if (showWindow)
                SendSignal(ShowWindowSignal);
            return 0;
        }

        log.Info("WhenFree starting");
        using var context = new TrayAppContext(log);
        if (showWindow)
            context.ShowMainForm();
        Application.Run(context);
        log.Info("WhenFree exiting");
        return 0;
    }

    private static void SendSignal(byte signal)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            pipe.Connect(timeout: 500);
            pipe.WriteByte(signal);
        }
        catch
        {
            // The other instance is shutting down or busy; nothing to do.
        }
    }
}
