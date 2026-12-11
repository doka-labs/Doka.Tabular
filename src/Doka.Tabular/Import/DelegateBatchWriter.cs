namespace Doka.Tabular;

/// <summary>Writes the batches of a delegate destination; every batch the function stores is written.</summary>
internal sealed class DelegateBatchWriter<T>
{
    private readonly Func<IReadOnlyList<T>, CancellationToken, Task> _write;

    public DelegateBatchWriter(
        Func<IReadOnlyList<T>, CancellationToken, Task> write
    )
    {
        _write = write;
    }

    public async Task<TabularBatchResult> WriteAsync(
        IReadOnlyList<T> batch,
        CancellationToken cancellationToken
    )
    {
        await _write(batch, cancellationToken)
            .ConfigureAwait(false);

        return TabularBatchResult.Written;
    }
}
