namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Claim of one file hash in one scope; the database guarantees one claim per journal, scope, and hash.</summary>
[PublicAPI]
public sealed class TabularImportClaim
{
    // ReSharper disable once UnusedMember.Local
    // WHY: EF Core materializes entities through this constructor.
    private TabularImportClaim() { }

    internal TabularImportClaim(
        string scope,
        Sha256Hash hash,
        Guid importId,
        DateTimeOffset now
    )
    {
        Scope = scope;
        ScopeKey = JournalStore.ScopeKey(scope);
        Hash = hash;
        CurrentImportId = importId;
        State = ImportClaimState.Running;
        UpdatedAt = now;
    }

    /// <summary>Gets the scope as compared by the journal; upper case when the journal ignores the scope case.</summary>
    public string Scope { get; private set; } = string.Empty;

    /// <summary>Gets the SHA-256 hash of the file.</summary>
    public Sha256Hash Hash { get; private set; } = null!;

    /// <summary>Gets the import that holds the claim.</summary>
    public Guid CurrentImportId { get; private set; }

    /// <summary>Gets the state.</summary>
    public ImportClaimState State { get; private set; }

    /// <summary>Gets the time of the last change.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    // ReSharper disable once UnusedAutoPropertyAccessor.Local
    // WHY: Mapped by EF as part of the key; read only in queries through EF.Property.
    private string ScopeKey { get; set; } = string.Empty;

    internal void Take(
        Guid importId,
        DateTimeOffset now
    )
    {
        CurrentImportId = importId;
        State = ImportClaimState.Running;
        UpdatedAt = now;
    }

    internal void Set(
        ImportClaimState state,
        DateTimeOffset now
    )
    {
        State = state;
        UpdatedAt = now;
    }
}
