namespace Doka.Tabular;

/// <summary>
/// Source coordinates of a record rejected because of its own data errors or by the write target: an EF Core target or
/// the writer of a <see cref="TabularBatchDestination" />.
/// </summary>
[PublicAPI]
public readonly struct TabularRejectedRecord
{
    internal TabularRejectedRecord(
        long recordNumber,
        long? rowNumber
    )
    {
        RecordNumber = recordNumber;
        RowNumber = rowNumber;
    }

    /// <summary>Gets the one-based logical record position, excluding the header.</summary>
    public long RecordNumber { get; }

    /// <summary>Gets the CSV line where the record starts or the worksheet row, when known.</summary>
    public long? RowNumber { get; }
}
