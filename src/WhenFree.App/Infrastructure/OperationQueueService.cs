using WhenFree.Core.Models;
using WhenFree.Core.Persistence;

namespace WhenFree.App.Infrastructure;

internal sealed class OperationQueueService(IQueueStore store)
{
    public event EventHandler? Changed;

    public async Task<QueuedOperation> EnqueueAsync(OperationType type, string source, string? destination = null)
    {
        source = Path.GetFullPath(source);
        destination = string.IsNullOrWhiteSpace(destination) ? null : Path.GetFullPath(destination);
        var duplicate = (await store.GetAllAsync()).FirstOrDefault(x => x.Status == OperationStatus.Waiting &&
            x.Operation == type && StringComparer.OrdinalIgnoreCase.Equals(x.Source, source) &&
            StringComparer.OrdinalIgnoreCase.Equals(x.Destination, destination));
        if (duplicate is not null) return duplicate;

        var operation = new QueuedOperation { Operation = type, Source = source, Destination = destination };
        await store.SaveAsync(operation);
        Changed?.Invoke(this, EventArgs.Empty);
        return operation;
    }

    public Task<IReadOnlyList<QueuedOperation>> GetAllAsync() => store.GetAllAsync();
    public async Task SaveAsync(QueuedOperation operation) { await store.SaveAsync(operation); Changed?.Invoke(this, EventArgs.Empty); }
    public async Task RemoveAsync(Guid id) { await store.DeleteAsync(id); Changed?.Invoke(this, EventArgs.Empty); }
    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
