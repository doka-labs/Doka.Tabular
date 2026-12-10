namespace Doka.Tabular.Samples.Controller;

/// <summary>Body of the export actions: the format, optional CSV settings, and an optional column selection.</summary>
public sealed record ArticleExportRequest(
    TabularType Type,
    char? CsvDelimiter,
    IReadOnlyList<string>? Columns = null
);
