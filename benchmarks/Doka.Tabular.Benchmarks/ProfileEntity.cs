namespace Doka.Tabular.Benchmarks;

/// <summary>The stored form of a standard record.</summary>
public sealed class ProfileEntity
{
    private ProfileEntity() { }

    // WHY: EF Core assigns the generated key when it saves or reads the entity.
    [UsedImplicitly(ImplicitUseKindFlags.Assign)]
    public long RowId { get; private init; }

    public int Id { get; private init; }

    public string Name { get; private init; } = string.Empty;

    public decimal Amount { get; private init; }

    public DateOnly Date { get; private init; }

    public bool Active { get; private init; }

    public string PostalCode { get; private init; } = string.Empty;

    public Guid Key { get; private init; }

    public static ProfileEntity From(
        ProfileRow row
    ) => new()
    {
        Id = row.Id,
        Name = row.Name,
        Amount = row.Amount,
        Date = row.Date,
        Active = row.Active,
        PostalCode = row.PostalCode,
        Key = row.Key,
    };
}
