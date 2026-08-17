namespace WhenFree.App;

internal static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WhenFree");

    public static string QueueDirectory { get; } = Path.Combine(Root, "queue");

    public static string LogFile { get; } = Path.Combine(Root, "logs", "whenfree.log");

    public static string ExecutablePath { get; } =
        Environment.ProcessPath ?? System.Windows.Forms.Application.ExecutablePath;
}
