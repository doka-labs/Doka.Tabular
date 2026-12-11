namespace Doka.Tabular;

/// <summary>The step of an import or export that a <see cref="TabularProgress" /> report describes.</summary>
[PublicAPI]
public enum TabularProgressPhase
{
    /// <summary>The records are read and checked; no write target receives them in this step.</summary>
    Reading,

    /// <summary>
    /// The first pass of an import that reads a table twice: every record is read and checked before the write target
    /// receives the first row.
    /// </summary>
    Checking,

    /// <summary>
    /// The write target receives the rows of an import, read in the same pass or in the second pass, or the rows of an
    /// export are read from the source and written.
    /// </summary>
    Writing,

    /// <summary>The call ended; the counters equal those of the report, whatever its status.</summary>
    Completed,
}
