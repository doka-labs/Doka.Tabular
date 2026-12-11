namespace Doka.Tabular;

/// <summary>
/// Write target of an import that the application implements, used through
/// <see cref="TabularBatchDestination.For{T}(ITabularBatchWriter{T}, TabularBatchOptions)" />. Tabular passes the
/// valid records in batches and then completes or abandons what was written, like a transaction: in a strict import
/// once per table, in a partial import after every batch.
/// </summary>
/// <typeparam name="T">The record type of the map; <see cref="TabularRow" /> for a <see cref="RowMap" />.</typeparam>
[PublicAPI]
public interface ITabularBatchWriter<in T>
{
    /// <summary>
    /// Writes one batch. The rows stay open until <see cref="CompleteAsync" /> confirms them or
    /// <see cref="AbandonAsync" /> discards them.
    /// </summary>
    /// <param name="batch">The records in file order; the list stays unchanged and belongs to the writer.</param>
    /// <param name="cancellationToken">A token that cancels the write; the batch is then abandoned.</param>
    /// <returns>
    /// <see cref="TabularBatchResult.Written" />, the rows the writer rejected, or
    /// <see cref="TabularBatchResult.Uncertain" />. An exception ends the run with
    /// <c>tabular.callback.failed</c> and abandons the open rows.
    /// </returns>
    Task<TabularBatchResult> WriteAsync(
        IReadOnlyList<T> batch,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Confirms every row written since the last completion or abandonment. Tabular does not cancel it, because a
    /// canceled completion would leave the stored state unknown.
    /// </summary>
    /// <returns>
    /// A task that ends when the rows are stored. An exception counts the open rows as uncertain and ends the run
    /// with <c>tabular.persistence.commitUnknown</c>.
    /// </returns>
    Task CompleteAsync();

    /// <summary>
    /// Discards every row written since the last completion or abandonment, also the rows of a batch whose write
    /// failed or was canceled. Tabular does not cancel it, because it is the cleanup of the run.
    /// </summary>
    /// <returns>
    /// A task that ends when the rows are discarded. An exception counts the open rows as uncertain and ends the run
    /// with <c>tabular.persistence.rollbackUnknown</c>.
    /// </returns>
    Task AbandonAsync();
}
