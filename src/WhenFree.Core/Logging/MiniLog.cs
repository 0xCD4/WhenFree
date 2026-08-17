namespace WhenFree.Core.Logging;

/// <summary>Tiny append-only log with a single rollover file, capped at 256 KB.</summary>
public sealed class MiniLog
{
    private const long MaxBytes = 256 * 1024;

    private readonly string _file;
    private readonly object _gate = new();

    public MiniLog(string file)
    {
        _file = file;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    }

    public void Info(string message) => Write("INFO", message);
    public void Warn(string message) => Write("WARN", message);
    public void Error(string message) => Write("ERROR", message);

    private void Write(string level, string message)
    {
        lock (_gate)
        {
            try
            {
                var info = new FileInfo(_file);
                if (info.Exists && info.Length > MaxBytes)
                    File.Move(_file, _file + ".old", overwrite: true);
                File.AppendAllText(_file,
                    $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}{Environment.NewLine}");
            }
            catch
            {
                // Logging must never take the app down.
            }
        }
    }
}
