namespace Doka.Tabular;

/// <summary>The live read counters of one table, which a progress report adds up over the tables of a call.</summary>
internal interface IReadCounts
{
    /// <summary>Gets the data records read so far; a second pass does not count them again.</summary>
    long RowsRead { get; }

    /// <summary>Gets the records rejected so far because of their own data errors.</summary>
    long RowsRejected { get; }
}
