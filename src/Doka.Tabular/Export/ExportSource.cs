namespace Doka.Tabular;

/// <summary>Synchronous or asynchronous export source; each source is enumerated exactly once.</summary>
internal sealed class ExportSource<T>
{
    private readonly IAsyncEnumerable<T>? _async;
    private readonly IEnumerable<T>? _sync;

    private ExportSource(
        IEnumerable<T>? sync,
        IAsyncEnumerable<T>? asynchronous
    )
    {
        _sync = sync;
        _async = asynchronous;
    }

    public static ExportSource<T> From(
        IEnumerable<T> rows
    ) => new(rows, null);

    public static ExportSource<T> From(
        IAsyncEnumerable<T> rows
    ) => new(null, rows);

    /// <summary>Uses the asynchronous enumeration of a query; <see langword="null" /> when the provider offers none.</summary>
    public static ExportSource<T>? FromQuery(
        IQueryable<T> rows
    ) => rows is IAsyncEnumerable<T> asynchronous
        ? new ExportSource<T>(null, asynchronous)
        : null;

    public async IAsyncEnumerable<T> EnumerateAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        if (_async is not null)
        {
            await foreach (var row in _async
                .WithCancellation(cancellationToken)
                .ConfigureAwait(false))
            {
                yield return row;
            }

            yield break;
        }

        foreach (var row in _sync!)
        {
            yield return row;
        }
    }
}
