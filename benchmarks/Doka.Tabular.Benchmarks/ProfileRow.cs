namespace Doka.Tabular.Benchmarks;

public sealed record ProfileRow(
    int Id,
    string Name,
    decimal Amount,
    DateOnly Date,
    bool Active,
    string PostalCode,
    Guid Key
);
