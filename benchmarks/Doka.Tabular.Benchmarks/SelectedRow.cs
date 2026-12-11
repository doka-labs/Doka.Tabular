namespace Doka.Tabular.Benchmarks;

/// <summary>The three selected columns of a standard row, read back by header.</summary>
public sealed record SelectedRow(
    Guid Key,
    string Name,
    int Id
);
