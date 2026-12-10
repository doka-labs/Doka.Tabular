namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Non-generic access to the context of a database description.</summary>
internal interface IContextSource
{
    bool IsBorrowed { get; }

    Task<(DbContext Context, bool Owned)> AcquireAsync(
        CancellationToken cancellationToken
    );

    bool TryReserve();

    void Release();
}
