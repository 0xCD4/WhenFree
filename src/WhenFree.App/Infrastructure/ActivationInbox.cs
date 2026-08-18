using System.Text.Json;

namespace WhenFree.App.Infrastructure;

internal static class ActivationInbox
{
    private static string DirectoryPath => Path.Combine(AppPaths.Root, "activation-inbox");

    public static void Write(string[] arguments)
    {
        Directory.CreateDirectory(DirectoryPath);
        var target = Path.Combine(DirectoryPath, $"{DateTimeOffset.UtcNow.UtcTicks:D20}-{Guid.NewGuid():N}.json");
        var temporary = target + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(arguments));
        File.Move(temporary, target);
    }

    public static IReadOnlyList<string[]> Drain()
    {
        if (!Directory.Exists(DirectoryPath)) return [];
        var commands = new List<string[]>();
        foreach (var file in Directory.EnumerateFiles(DirectoryPath, "*.json").OrderBy(x => x, StringComparer.Ordinal))
        {
            try
            {
                var command = JsonSerializer.Deserialize<string[]>(File.ReadAllText(file));
                if (command is { Length: > 0 }) commands.Add(command);
                File.Delete(file);
            }
            catch (IOException) { }
            catch (JsonException) { File.Delete(file); }
        }
        return commands;
    }
}
