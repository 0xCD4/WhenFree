using WhenFree.Core.Models;
using WhenFree.Core.Persistence;

namespace WhenFree.Core.Tests;

public sealed class QueueStoreTests
{
    [Fact]
    public async Task Save_and_reload_preserves_operation()
    {
        using var temp = new TemporaryDirectory();
        var firstStore = new JsonQueueStore(temp.Path);
        var operation = new QueuedOperation { Operation = OperationType.Move, Source = @"C:\a.txt", Destination = @"D:\a.txt" };
        await firstStore.SaveAsync(operation);

        var afterRestart = await new JsonQueueStore(temp.Path).GetAsync(operation.Id);

        Assert.NotNull(afterRestart);
        Assert.Equal(operation, afterRestart);
    }

    [Fact]
    public async Task Delete_removes_operation()
    {
        using var temp = new TemporaryDirectory();
        var store = new JsonQueueStore(temp.Path);
        var operation = new QueuedOperation { Operation = OperationType.Delete, Source = @"C:\a.txt" };
        await store.SaveAsync(operation);
        await store.DeleteAsync(operation.Id);
        Assert.Empty(await store.GetAllAsync());
    }
}
