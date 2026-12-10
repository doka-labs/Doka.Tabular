namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Read target of an import: a row without a matching record is a row error.</summary>
/// <typeparam name="TDto">The record type.</typeparam>
[PublicAPI]
public abstract class TabularLookupTarget<TDto> : TabularImportDestination<TDto>
{
    private protected TabularLookupTarget(
        TargetView view
    )
    {
        View = view;
    }

    internal TargetView View { get; }

    /// <summary>Returns a view with other write settings.</summary>
    /// <param name="options">The write settings.</param>
    /// <returns>The new view.</returns>
    public TabularLookupTarget<TDto> WithOptions(
        TabularWriteOptions options
    )
    {
        ArgumentNullException.ThrowIfNull(options);

        return With(View with { Options = options });
    }

    /// <summary>Returns a view that records the import in <paramref name="journal" /> and protects against duplicate files.</summary>
    /// <param name="journal">The journal.</param>
    /// <param name="options">Scope, file details, duplicate behavior, and completion function.</param>
    /// <returns>The new view.</returns>
    public TabularLookupTarget<TDto> WithImportLog(
        TabularJournal journal,
        TabularImportLogOptions options
    )
    {
        ArgumentNullException.ThrowIfNull(journal);
        ArgumentNullException.ThrowIfNull(options);

        return With(View with { Journal = new ImportLogBinding(journal, options) });
    }

    internal override IImportSink<TDto> CreateSink(
        ImportCall call
    ) => new WriteSink<TDto>(
        call,
        View.Definition.Database,
        [new BoundTarget(View.Definition, null, 0)],
        View.Options,
        View.Journal,
        item => [item!]);

    private protected abstract TabularLookupTarget<TDto> With(
        TargetView view
    );
}
