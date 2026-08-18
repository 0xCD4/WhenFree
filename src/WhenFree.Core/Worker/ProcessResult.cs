using WhenFree.Core.Models;

namespace WhenFree.Core.Worker;

public sealed record ProcessResult(QueuedOperation Operation, bool Changed);
