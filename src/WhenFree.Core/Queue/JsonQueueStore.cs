using System.Text.Json;
using System.Text.Json.Serialization;
using WhenFree.Core.Models;

namespace WhenFree.Core.Queue;

/// <summary>
/// Persists each queued job as one JSON file in a directory. One file per job
/// keeps writes atomic (temp file + rename) and avoids cross-process clashes
/// between the enqueue command and the background worker.
/// </summary>
public sealed class JsonQueueStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly string _directory;

    public JsonQueueStore(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(directory);
    }

    public void Save(QueuedJob job)
    {
        string path = PathFor(job.Id);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(job, Options));
        File.Move(temp, path, overwrite: true);
    }

    public IReadOnlyList<QueuedJob> LoadAll()
    {
        var jobs = new List<QueuedJob>();
        foreach (string file in Directory.EnumerateFiles(_directory, "*.json"))
        {
            try
            {
                var job = JsonSerializer.Deserialize<QueuedJob>(File.ReadAllText(file), Options);
                if (job is { Id.Length: > 0, Source.Length: > 0 })
                    jobs.Add(job);
                else
                    Quarantine(file);
            }
            catch (JsonException)
            {
                Quarantine(file);
            }
            catch (IOException)
            {
                // Being written by another process right now; pick it up next pass.
            }
        }
        return jobs.OrderBy(j => j.CreatedAt).ToList();
    }

    public void Remove(string id)
    {
        try
        {
            File.Delete(PathFor(id));
        }
        catch (IOException)
        {
        }
    }

    public bool ContainsEquivalent(JobOperation operation, string source, string? destination)
        => LoadAll().Any(j =>
            j.Operation == operation &&
            string.Equals(j.Source, source, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(j.Destination ?? "", destination ?? "", StringComparison.OrdinalIgnoreCase));

    private string PathFor(string id) => Path.Combine(_directory, id + ".json");

    private static void Quarantine(string file)
    {
        try
        {
            File.Move(file, file + ".bad", overwrite: true);
        }
        catch (IOException)
        {
        }
    }
}
