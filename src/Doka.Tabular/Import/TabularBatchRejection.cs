namespace Doka.Tabular;

/// <summary>A row of a batch that the writer of a <see cref="TabularBatchDestination" /> did not write.</summary>
[PublicAPI]
public sealed class TabularBatchRejection
{
    /// <summary>Creates a rejection.</summary>
    /// <param name="index">The zero-based position of the row in the batch.</param>
    /// <param name="code">The error code of the row in the report, for example an own code of the application.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index" /> is negative.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="code" /> is <see langword="null" />.</exception>
    public TabularBatchRejection(
        int index,
        TabularErrorCode code
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentNullException.ThrowIfNull(code);

        Index = index;
        Code = code;
    }

    /// <summary>Gets the zero-based position of the row in the batch.</summary>
    public int Index { get; }

    /// <summary>Gets the error code of the row in the report.</summary>
    public TabularErrorCode Code { get; }
}
