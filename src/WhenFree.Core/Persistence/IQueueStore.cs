using WhenFree.Core.Models;

namespace WhenFree.Core.Persistence;

public interface IQueueStore
{
    Task<IReadOnlyList<QueuedOperation>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<QueuedOperation?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task SaveAsync(QueuedOperation operation, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
