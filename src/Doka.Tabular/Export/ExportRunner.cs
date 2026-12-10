namespace Doka.Tabular;

/// <summary>Entry point of one export against its target: publication, buffering, storage, journal, and report.</summary>
internal static class ExportRunner
{
    /// <summary>The producer of an export that a configuration error stopped before the first row.</summary>
    public static Task<ProduceResult> NothingProduced(
        Stream output,
        CancellationToken cancellationToken
    ) => Task.FromResult(new ProduceResult(false, false, 0, 0));

    public static Task<ExportRunResult> RunAsync(
        ExportTarget target,
        Func<Stream, CancellationToken, Task<ProduceResult>> produce,
        ErrorCollector errors,
        OperationScope scope,
        ResourceLimits limits,
        string formatName,
        string contentType,
        CancellationToken cancellationToken
    ) => new ExportRun(
        produce,
        errors,
        scope,
        limits,
        formatName,
        contentType,
        cancellationToken).RunAsync(target);
}
