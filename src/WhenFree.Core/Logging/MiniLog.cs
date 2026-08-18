using System.Text;
using WhenFree.Core.Models;

namespace WhenFree.Core.Logging;

public sealed class MiniLog(string path, long maxBytes = 256 * 1024)
{
    private readonly object _gate = new();

    public void Write(QueuedOperation operation, string result)
    {
        lock (_gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (File.Exists(path) && new FileInfo(path).Length >= maxBytes)
                File.Move(path, path + ".1", true);
            var safeResult = result.Replace('\r', ' ').Replace('\n', ' ');
            File.AppendAllText(path,
                $"{DateTimeOffset.UtcNow:O}\tid={operation.Id:D}\ttype={operation.Operation}\tattempt={operation.AttemptCount}\tresult={safeResult}\tcode={operation.LastErrorCode?.ToString() ?? "-"}{Environment.NewLine}",
                Encoding.UTF8);
        }
    }
}
