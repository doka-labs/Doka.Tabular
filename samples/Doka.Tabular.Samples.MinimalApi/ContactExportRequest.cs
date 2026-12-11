namespace Doka.Tabular.Samples.MinimalApi;

/// <summary>
/// Body of the export endpoints: format, visible columns, and language of the headers; a language without
/// translations keeps the column codes of the map.
/// </summary>
public sealed record ContactExportRequest(
    TabularType Type,
    IReadOnlyList<string> Columns,
    string Language
);
