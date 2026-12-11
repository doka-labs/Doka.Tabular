namespace Doka.Tabular;

/// <summary>Entry point of a single-table import.</summary>
internal static class ImportRunner
{
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public static async Task<ImportReport<TItem>> RunAsync<TItem>(
        ImportInput input,
        IImportFormat format,
        ImportShape<TItem> shape,
        ImportSettings settings,
        ConversionContext context,
        IImportSink<TItem>? sink,
        ResourceLimits limits,
        OperationScope scope,
        IReadOnlyList<TabularError> preconditions,
        CancellationToken cancellationToken
    )
    {
        var run = new ImportRun<TItem>(
            input,
            format,
            shape,
            settings,
            context,
            sink,
            limits,
            scope,
            preconditions,
            cancellationToken);

        await using (run.ConfigureAwait(false))
        {
            return await run
                .RunAsync()
                .ConfigureAwait(false);
        }
    }
}
