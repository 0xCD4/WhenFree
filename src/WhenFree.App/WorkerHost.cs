using WhenFree.Core.Logging;
using WhenFree.Core.Models;
using WhenFree.Core.Queue;
using WhenFree.Core.Worker;

namespace WhenFree.App;

/// <summary>
/// The background retry loop. Sleeps until the next job is due (or forever
/// when the queue is empty) and is woken by the pipe server / queue watcher,
/// so idle CPU usage is effectively zero.
/// </summary>
internal sealed class WorkerHost
{
    private readonly JsonQueueStore _store;
    private readonly JobProcessor _processor;
    private readonly MiniLog _log;
    private readonly SemaphoreSlim _wake = new(0, 1);
    private Task? _loop;

    public event Action<QueuedJob, JobOutcome>? JobFinished;
    public event Action<int>? PendingCountChanged;

    public WorkerHost(JsonQueueStore store, JobProcessor processor, MiniLog log)
    {
        _store = store;
        _processor = processor;
        _log = log;
    }

    public void Start(CancellationToken token) => _loop = Task.Run(() => RunAsync(token), token);

    public void Wake()
    {
        try
        {
            _wake.Release();
        }
        catch (SemaphoreFullException)
        {
            // A wake-up is already pending; that is enough.
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TimeSpan wait;
            try
            {
                wait = ProcessDueJobs();
            }
            catch (Exception ex)
            {
                _log.Error("Worker: " + ex);
                wait = TimeSpan.FromSeconds(10);
            }

            try
            {
                await _wake.WaitAsync(wait, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private TimeSpan ProcessDueJobs()
    {
        var now = DateTimeOffset.Now;
        foreach (QueuedJob job in _store.LoadAll())
        {
            if (job.NextAttemptAt > now)
                continue;

            JobOutcome outcome = _processor.Process(job, now);
            if (outcome.Kind == OutcomeKind.Retrying)
            {
                _store.Save(job);
                // Keep the log small: don't record every retry of a long wait.
                if (job.AttemptCount == 1 || job.AttemptCount % 25 == 0)
                    _log.Info($"Waiting: {job.Operation} {job.Source} ({outcome.Message}), attempt {job.AttemptCount}");
            }
            else
            {
                _store.Remove(job.Id);
                _log.Info($"{outcome.Kind}: {job.Operation} {job.Source} — {outcome.Message}");
                JobFinished?.Invoke(job, outcome);
            }
        }

        IReadOnlyList<QueuedJob> pending = _store.LoadAll();
        PendingCountChanged?.Invoke(pending.Count);
        if (pending.Count == 0)
            return Timeout.InfiniteTimeSpan;

        TimeSpan untilNext = pending.Min(j => j.NextAttemptAt) - DateTimeOffset.Now;
        return untilNext < TimeSpan.FromMilliseconds(250) ? TimeSpan.FromMilliseconds(250) : untilNext;
    }
}
