namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Settings of one deletion of a stored export.</summary>
[PublicAPI]
public sealed record ExportDeletionOptions
{
    /// <summary>
    /// Gets whether an export still marked as running may be deleted. The application sets it only after it made sure
    /// the export ended, for example after the journal database failed during the last steps of an export; deleting
    /// an export that still runs lets it become ready again.
    /// </summary>
    public bool AllowUnfinished { get; init; }
}
