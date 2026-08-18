namespace WhenFree.Core.Models;

public sealed record AppSettings
{
    public bool StartWithWindows { get; init; } = true;
    public bool ShowNotifications { get; init; } = true;
    public bool MinimizeToTray { get; init; } = true;
    public int CheckIntervalSeconds { get; init; } = 5;
    public int MaxRetryHours { get; init; } = 24;

    public AppSettings Normalize() => this with
    {
        CheckIntervalSeconds = Math.Clamp(CheckIntervalSeconds, 2, 300),
        MaxRetryHours = Math.Clamp(MaxRetryHours, 1, 168)
    };
}
