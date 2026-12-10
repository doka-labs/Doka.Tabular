namespace Doka.Tabular;

/// <summary>Write target of an import, implemented by the EF package.</summary>
internal interface IImportSink<TItem> : IAsyncDisposable
{
    /// <summary>Gets whether the target needs the SHA-256 hash of the input before reading (import journal).</summary>
    bool RequiresInputHash { get; }

    /// <summary>Gets the identity of the shared context and transaction; targets with the same group can commit together.</summary>
    object TransactionGroup { get; }

    /// <summary>Gets whether a multi-sheet import uses own transaction boundaries per sheet.</summary>
    bool TransactionPerSheet { get; }

    /// <summary>Checks configuration, context, and transaction before the first read.</summary>
    Task<SinkPreparation> PrepareAsync(
        ImportSinkStart start,
        CancellationToken cancellationToken
    );

    /// <summary>Writes the start of the import log before the input is read, so that an abort while hashing is logged.</summary>
    Task<SinkPreparation> StartJournalAsync(
        CancellationToken cancellationToken
    );

    /// <summary>Decides the journal gate from the hash of the input bytes, before the first data write.</summary>
    Task<SinkPreparation> GateAsync(
        Sha256Hash hash,
        long byteSize,
        CancellationToken cancellationToken
    );

    /// <summary>Writes one table (CSV file or sheet) of validated rows according to the strategy.</summary>
    Task<SinkOutcome<TItem>> WriteAsync(
        IReadOnlyList<ImportedRow<TItem>> rows,
        ImportSinkWrite write,
        CancellationToken cancellationToken
    );

    /// <summary>Rolls back an open transaction that spans several tables after a later table failed.</summary>
    Task<SinkOutcome<TItem>> AbandonAsync();

    /// <summary>Releases the own resources of the import before any completion callback; repeated calls do nothing.</summary>
    Task ReleaseAsync();

    /// <summary>Completes journal records and runs the completion callback; returns an error of the callback.</summary>
    Task<IReadOnlyList<TabularError>> FinishAsync(
        ImportReportData report
    );
}
