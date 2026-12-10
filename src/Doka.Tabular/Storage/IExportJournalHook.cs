namespace Doka.Tabular;

/// <summary>Journal hook of a stored export; implemented by the EF package.</summary>
internal interface IExportJournalHook
{
    /// <summary>Checks the registration of the journal before the first write; returns configuration errors.</summary>
    Task<IReadOnlyList<TabularError>> CheckAsync(
        CancellationToken cancellationToken
    );

    Task<ExportJournalSession> StartAsync(
        ExportJournalStart start,
        CancellationToken cancellationToken
    );
}
