namespace Doka.Tabular;

internal sealed record ImportSinkWrite(
    ImportStrategy Strategy,
    bool ReadAborted,
    bool IsLastTable
);
