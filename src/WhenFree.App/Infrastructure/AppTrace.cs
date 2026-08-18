namespace WhenFree.App.Infrastructure;

internal static class AppTrace
{
    private static readonly object Gate = new();
    public static void Write(string stage, Exception? exception = null)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AppPaths.Log)!);
                var message = exception is null ? stage : $"{stage}: {exception}";
                File.AppendAllText(AppPaths.Log, $"{DateTimeOffset.UtcNow:O}\tapp={message.Replace('\r', ' ').Replace('\n', ' ')}{Environment.NewLine}");
            }
        }
        catch { }
    }
}
