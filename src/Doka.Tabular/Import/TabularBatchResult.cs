namespace Doka.Tabular;

/// <summary>What the writer of a <see cref="TabularBatchDestination" /> did with one batch.</summary>
[PublicAPI]
public sealed class TabularBatchResult
{
    private TabularBatchResult(
        IReadOnlyList<TabularBatchRejection> rejections,
        bool isUncertain
    )
    {
        Rejections = rejections;
        IsUncertain = isUncertain;
    }

    /// <summary>Gets the result of a batch whose rows were all written.</summary>
    public static TabularBatchResult Written { get; } = new([], false);

    /// <summary>
    /// Gets the result of a batch whose outcome the writer does not know, for example after a lost connection. The
    /// open rows count as <c>RowsUncertain</c>, the run ends with <c>tabular.persistence.commitUnknown</c>, and
    /// Tabular neither completes nor abandons them.
    /// </summary>
    public static TabularBatchResult Uncertain { get; } = new([], true);

    /// <summary>Gets the rows the writer did not write.</summary>
    internal IReadOnlyList<TabularBatchRejection> Rejections { get; }

    /// <summary>Gets whether the writer does not know what it stored.</summary>
    internal bool IsUncertain { get; }

    /// <summary>
    /// Creates the result of a batch whose other rows were written. Each rejected row becomes a data error with its
    /// code and location in the report; an empty list means every row was written.
    /// </summary>
    /// <param name="rejections">The rejected rows, each position at most once.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="rejections" /> or one of its entries is <see langword="null" />.</exception>
    public static TabularBatchResult Rejected(
        IReadOnlyList<TabularBatchRejection> rejections
    )
    {
        ArgumentNullException.ThrowIfNull(rejections);
        TabularBatchRejection[] copy = [.. rejections];
        foreach (var rejection in copy)
        {
            ArgumentNullException.ThrowIfNull(rejection, nameof(rejections));
        }

        return new TabularBatchResult(copy, false);
    }
}
