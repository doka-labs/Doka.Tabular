namespace Doka.Tabular.Tests.Infrastructure;

/// <summary>
/// A batch writer that keeps written rows open until they are completed, like a transactional store of an
/// application, logs every call, and answers, throws, or cancels in a chosen batch.
/// </summary>
internal sealed class RecordingBatchWriter<T> : ITabularBatchWriter<T>
{
    private readonly List<T> _open = [];

    /// <summary>Gets the calls in order: <c>write N</c> with the batch size, <c>complete</c>, <c>abandon</c>.</summary>
    public List<string> Calls { get; } = [];

    /// <summary>Gets the rows of completed batches.</summary>
    public List<T> Stored { get; } = [];

    /// <summary>Gets the answer to the batch with the given one-based number; without it, all are written.</summary>
    public Func<int, TabularBatchResult?>? Answer { get; init; }

    /// <summary>Gets the one-based number of the batch whose write throws; zero for none.</summary>
    public int FailingBatch { get; init; }

    /// <summary>Gets the one-based number of the batch whose write cancels <see cref="Cancellation" />.</summary>
    public int CancelingBatch { get; init; }

    public CancellationTokenSource? Cancellation { get; init; }

    public bool FailCompletion { get; init; }

    public bool FailAbandonment { get; init; }

    public Task<TabularBatchResult> WriteAsync(
        IReadOnlyList<T> batch,
        CancellationToken cancellationToken
    )
    {
        Calls.Add($"write {batch.Count}");
        var number = Calls.Count(call => call.StartsWith("write", StringComparison.Ordinal));
        if (number == CancelingBatch)
        {
            Cancellation!.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (number == FailingBatch)
        {
            throw new InvalidOperationException("The store is offline.");
        }

        var result = Answer is null
            ? TabularBatchResult.Written
            : Answer(number);

        var rejected = result?.Rejections ?? [];
        _open.AddRange(batch.Where((_, index) => rejected.All(rejection => rejection.Index != index)));

        return Task.FromResult(result!);
    }

    public Task CompleteAsync()
    {
        Calls.Add("complete");
        if (FailCompletion)
        {
            throw new InvalidOperationException("The store lost the connection.");
        }

        Stored.AddRange(_open);
        _open.Clear();

        return Task.CompletedTask;
    }

    public Task AbandonAsync()
    {
        Calls.Add("abandon");
        if (FailAbandonment)
        {
            throw new InvalidOperationException("The store lost the connection.");
        }

        _open.Clear();

        return Task.CompletedTask;
    }
}
