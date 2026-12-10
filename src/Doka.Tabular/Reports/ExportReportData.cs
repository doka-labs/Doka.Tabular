namespace Doka.Tabular;

internal sealed record ExportReportData(
    ReportStatus Status,
    bool IsComplete,
    long RowsRead,
    long RowsWritten,
    IReadOnlyList<TabularError> Errors,
    long TotalErrorCount,
    long OmittedErrorCount,
    TabularError? FatalError,
    PathOutputState? PathOutput,
    StreamOutputState? StreamOutput,
    Guid? FileId,
    TabularReportDiagnostics Diagnostics
);
