namespace Doka.Tabular.Benchmarks;

/// <summary>A standard row whose amount is text, so a file can carry invalid amounts.</summary>
public sealed record ErrorSourceRow(
    int Id,
    string Name,
    string Amount,
    DateOnly Date,
    bool Active,
    string PostalCode,
    Guid Key
);
