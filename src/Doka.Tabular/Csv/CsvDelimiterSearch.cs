namespace Doka.Tabular.Csv;

/// <summary>The delimiter candidates of a call and how many records at the start of the input decide.</summary>
internal sealed record CsvDelimiterSearch(
    IReadOnlyList<char> Candidates,
    int Records
);
