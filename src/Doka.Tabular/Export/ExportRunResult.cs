namespace Doka.Tabular;

internal sealed record ExportRunResult(
    ExportReport Report,
    Stream? File
);
