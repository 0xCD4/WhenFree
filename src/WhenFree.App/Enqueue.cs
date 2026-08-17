using System.Diagnostics;
using System.IO.Pipes;
using WhenFree.Core.Logging;
using WhenFree.Core.Models;
using WhenFree.Core.Queue;

namespace WhenFree.App;

/// <summary>
/// Runs in the short-lived process launched by the Explorer context menu:
/// gathers the destination if needed, writes the job file, wakes (or starts)
/// the background tray app, then exits.
/// </summary>
internal static class Enqueue
{
    public static int Delete(string source, MiniLog log)
        => Add(JobOperation.Delete, source, destination: null, log);

    public static int MoveWithDialog(string source, MiniLog log)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = $"Move \"{DisplayName(source)}\" to…",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
        };
        if (dialog.ShowDialog() != DialogResult.OK)
            return 0;

        string destination = Path.Combine(dialog.SelectedPath, DisplayName(source));
        if (PathsEqual(destination, source))
            return 0;
        return Add(JobOperation.Move, source, destination, log);
    }

    public static int RenameWithDialog(string source, MiniLog log)
    {
        using var dialog = new RenameDialog(DisplayName(source));
        if (dialog.ShowDialog() != DialogResult.OK)
            return 0;

        string destination = Path.Combine(Path.GetDirectoryName(source.TrimEnd('\\'))!, dialog.NewName);
        if (PathsEqual(destination, source))
            return 0;
        return Add(JobOperation.Rename, source, destination, log);
    }

    private static int Add(JobOperation operation, string source, string? destination, MiniLog log)
    {
        if (!File.Exists(source) && !Directory.Exists(source))
        {
            MessageBox.Show($"Not found:\n{source}", "WhenFree",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }

        var store = new JsonQueueStore(AppPaths.QueueDirectory);
        if (!store.ContainsEquivalent(operation, source, destination))
        {
            var now = DateTimeOffset.Now;
            store.Save(new QueuedJob
            {
                Operation = operation,
                Source = source,
                Destination = destination,
                CreatedAt = now,
                NextAttemptAt = now,
            });
            log.Info($"Queued {operation} {source}" + (destination is null ? "" : $" -> {destination}"));
        }

        WakeOrStartApp();
        return 0;
    }

    private static void WakeOrStartApp()
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", Program.PipeName, PipeDirection.Out);
            pipe.Connect(timeout: 500);
            pipe.WriteByte(Program.WakeSignal);
            return;
        }
        catch
        {
            // Not running (or pipe busy) — fall through and start it.
        }

        try
        {
            Process.Start(new ProcessStartInfo(AppPaths.ExecutablePath, "background")
            {
                UseShellExecute = true,
            });
        }
        catch
        {
            // The job file is on disk; it will run the next time WhenFree starts.
        }
    }

    private static string DisplayName(string path) => Path.GetFileName(path.TrimEnd('\\'));

    private static bool PathsEqual(string a, string b)
        => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
}
