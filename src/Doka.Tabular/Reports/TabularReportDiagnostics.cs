namespace Doka.Tabular;

/// <summary>Correlation data of one call.</summary>
[PublicAPI]
public sealed class TabularReportDiagnostics
{
    internal TabularReportDiagnostics(
        Guid operationId
    )
    {
        OperationId = operationId;
    }

    /// <summary>Gets the identifier of the call, also present in every log event and as activity tag.</summary>
    public Guid OperationId { get; }
}
