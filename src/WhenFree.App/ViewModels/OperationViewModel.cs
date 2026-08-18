using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using WhenFree.Core.Models;

namespace WhenFree.App.ViewModels;

internal sealed class OperationViewModel
{
    public OperationViewModel(QueuedOperation model) => Model = model;
    public QueuedOperation Model { get; }
    private QueuedOperation model => Model;
    public Guid Id => model.Id;
    public string Title => model.Operation.ToString();
    public string Glyph => model.Operation switch { OperationType.Delete => "\uE74D", OperationType.Move => "\uE8DE", _ => "\uE8AC" };
    public string Source => model.Source;
    public string Destination => model.Destination is null ? "" : $"→  {model.Destination}";
    public bool HasDestination => model.Destination is not null;
    public string Status => model.Status.ToString();
    public Brush StatusBrush => new SolidColorBrush(model.Status switch
    {
        OperationStatus.Completed => ColorHelper.FromArgb(255, 74, 222, 128),
        OperationStatus.Failed => ColorHelper.FromArgb(255, 248, 113, 113),
        OperationStatus.Cancelled => ColorHelper.FromArgb(255, 156, 163, 175),
        _ => ColorHelper.FromArgb(255, 245, 197, 66)
    });
    public string Detail => model.Status switch
    {
        OperationStatus.Waiting when model.NextAttemptAt is { } due => $"Retrying in {Math.Max(0, (int)Math.Ceiling((due - DateTimeOffset.UtcNow).TotalSeconds))} sec · {model.AttemptCount} attempts",
        OperationStatus.Completed => $"Completed {Relative(model.CompletedAt)}",
        OperationStatus.Failed => model.LastError ?? "Operation failed",
        OperationStatus.Cancelled => "Cancelled",
        _ => $"Created {Relative(model.CreatedAt)}"
    };
    public string Created => $"Added {Relative(model.CreatedAt)}";

    private static string Relative(DateTimeOffset? value)
    {
        if (value is null) return "";
        var elapsed = DateTimeOffset.UtcNow - value.Value;
        if (elapsed.TotalMinutes < 1) return "just now";
        if (elapsed.TotalHours < 1) return $"{(int)elapsed.TotalMinutes} min ago";
        if (elapsed.TotalDays < 1) return $"{(int)elapsed.TotalHours} hr ago";
        return value.Value.ToLocalTime().ToString("g");
    }
}
