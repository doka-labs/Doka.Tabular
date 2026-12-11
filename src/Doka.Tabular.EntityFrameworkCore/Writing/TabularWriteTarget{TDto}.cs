namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>
/// Write target of an import (insert or upsert). Views created with <see cref="WithOptions" /> and
/// <see cref="WithImportLog" /> are immutable and share the target definition.
/// </summary>
/// <typeparam name="TDto">The record type.</typeparam>
[PublicAPI]
public abstract class TabularWriteTarget<TDto> : TabularImportDestination<TDto>
{
    private protected TabularWriteTarget(
        TargetView view,
        TabularSourceKey<TDto>? sourceKey
    )
    {
        View = view;
        Key = sourceKey;
    }

    internal TargetView View { get; }

    internal TabularSourceKey<TDto>? Key { get; }

    internal override IReadOnlyList<TabularSourceKey> SourceKeys => Key is null
        ? []
        : [Key];

    /// <summary>Returns a view with other write settings.</summary>
    /// <param name="options">The write settings.</param>
    /// <returns>The new view.</returns>
    public TabularWriteTarget<TDto> WithOptions(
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
    public TabularWriteTarget<TDto> WithImportLog(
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

    private protected abstract TabularWriteTarget<TDto> With(
        TargetView view
    );
}
