using WhenFree.Core.Models;
using WhenFree.Core.Queue;
using Xunit;

namespace WhenFree.Core.Tests;

public sealed class JsonQueueStoreTests : IDisposable
{
    private readonly string _directory;
    private readonly JsonQueueStore _store;

    public JsonQueueStoreTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "WhenFreeTests", Guid.NewGuid().ToString());
        _store = new JsonQueueStore(_directory);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void SaveAndLoad_RoundTripsAllFields()
    {
        var job = new QueuedJob
        {
            Operation = JobOperation.Move,
            Source = @"C:\data\a.txt",
            Destination = @"D:\b.txt",
            CreatedAt = new DateTimeOffset(2026, 8, 17, 12, 0, 0, TimeSpan.FromHours(3)),
            AttemptCount = 4,
            NextAttemptAt = new DateTimeOffset(2026, 8, 17, 12, 5, 0, TimeSpan.FromHours(3)),
            Status = JobStatus.Waiting,
            LastError = "in use by another process",
        };

        _store.Save(job);
        var loaded = Assert.Single(_store.LoadAll());

        Assert.Equal(job.Id, loaded.Id);
        Assert.Equal(job.Operation, loaded.Operation);
        Assert.Equal(job.Source, loaded.Source);
        Assert.Equal(job.Destination, loaded.Destination);
        Assert.Equal(job.CreatedAt, loaded.CreatedAt);
        Assert.Equal(job.AttemptCount, loaded.AttemptCount);
        Assert.Equal(job.NextAttemptAt, loaded.NextAttemptAt);
        Assert.Equal(job.Status, loaded.Status);
        Assert.Equal(job.LastError, loaded.LastError);
    }

    [Fact]
    public void Save_OverwritesExistingJobWithSameId()
    {
        var job = new QueuedJob { Source = @"C:\x", CreatedAt = DateTimeOffset.Now };
        _store.Save(job);
        job.AttemptCount = 7;
        _store.Save(job);

        var loaded = Assert.Single(_store.LoadAll());
        Assert.Equal(7, loaded.AttemptCount);
    }

    [Fact]
    public void Remove_DeletesTheJobFile()
    {
        var job = new QueuedJob { Source = @"C:\x", CreatedAt = DateTimeOffset.Now };
        _store.Save(job);
        _store.Remove(job.Id);
        Assert.Empty(_store.LoadAll());
    }

    [Fact]
    public void LoadAll_QuarantinesCorruptFiles()
    {
        File.WriteAllText(Path.Combine(_directory, "broken.json"), "{ not valid json !!");
        var good = new QueuedJob { Source = @"C:\x", CreatedAt = DateTimeOffset.Now };
        _store.Save(good);

        var loaded = _store.LoadAll();

        Assert.Single(loaded);
        Assert.True(File.Exists(Path.Combine(_directory, "broken.json.bad")));
        Assert.False(File.Exists(Path.Combine(_directory, "broken.json")));
    }

    [Fact]
    public void LoadAll_OrdersByCreatedAt()
    {
        var now = DateTimeOffset.Now;
        var newer = new QueuedJob { Source = @"C:\newer", CreatedAt = now };
        var older = new QueuedJob { Source = @"C:\older", CreatedAt = now - TimeSpan.FromMinutes(5) };
        _store.Save(newer);
        _store.Save(older);

        var loaded = _store.LoadAll();
        Assert.Equal(@"C:\older", loaded[0].Source);
        Assert.Equal(@"C:\newer", loaded[1].Source);
    }

    [Fact]
    public void ContainsEquivalent_MatchesCaseInsensitively()
    {
        _store.Save(new QueuedJob
        {
            Operation = JobOperation.Delete,
            Source = @"C:\Data\File.txt",
            CreatedAt = DateTimeOffset.Now,
        });

        Assert.True(_store.ContainsEquivalent(JobOperation.Delete, @"c:\data\file.TXT", null));
        Assert.False(_store.ContainsEquivalent(JobOperation.Move, @"c:\data\file.TXT", null));
    }
}
