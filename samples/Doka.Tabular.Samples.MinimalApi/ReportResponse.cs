namespace Doka.Tabular.Samples.MinimalApi;

/// <summary>Response shape for reports; codes are stable and translated by the client.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record ReportResponse(
    Guid OperationId,
    string Status,
    long Rows,
    long TotalErrorCount,
    IReadOnlyList<ErrorResponse> Errors
);
