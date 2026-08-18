using System.Text.Json;
using System.Text.Json.Serialization;
using WhenFree.Core.Models;

namespace WhenFree.Core.Persistence;

public sealed class JsonQueueStore : IQueueStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };
    private readonly string _directory;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public JsonQueueStore(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(_directory);
    }

    public async Task<IReadOnlyList<QueuedOperation>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var operations = new List<QueuedOperation>();
            foreach (var path in Directory.EnumerateFiles(_directory, "*.json"))
            {
                try
                {
                    await using var stream = File.OpenRead(path);
                    var item = await JsonSerializer.DeserializeAsync<QueuedOperation>(stream, JsonOptions, cancellationToken);
                    if (item is not null) operations.Add(item);
                }
                catch (JsonException) { /* Leave corrupt files untouched for diagnosis. */ }
                catch (IOException) { /* A concurrent antivirus scan should not break the queue. */ }
            }

            return operations.OrderByDescending(x => x.CreatedAt).ToArray();
        }
        finally { _gate.Release(); }
    }

    public async Task<QueuedOperation?> GetAsync(Guid id, CancellationToken cancellationToken = default)
        => (await GetAllAsync(cancellationToken)).FirstOrDefault(x => x.Id == id);

    public async Task SaveAsync(QueuedOperation operation, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(_directory);
            var target = Path.Combine(_directory, $"{operation.Id:D}.json");
            var temporary = target + $".{Guid.NewGuid():N}.tmp";
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                             4096, FileOptions.WriteThrough | FileOptions.Asynchronous))
            {
                await JsonSerializer.SerializeAsync(stream, operation, JsonOptions, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }
            File.Move(temporary, target, true);
        }
        finally { _gate.Release(); }
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try { File.Delete(Path.Combine(_directory, $"{id:D}.json")); }
        finally { _gate.Release(); }
    }
}
