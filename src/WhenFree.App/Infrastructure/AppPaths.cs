namespace WhenFree.App.Infrastructure;

internal static class AppPaths
{
    public static string Root { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WhenFree");
    public static string Queue { get; } = Path.Combine(Root, "queue");
    public static string Settings { get; } = Path.Combine(Root, "settings.json");
    public static string Log { get; } = Path.Combine(Root, "logs", "whenfree.log");
}
