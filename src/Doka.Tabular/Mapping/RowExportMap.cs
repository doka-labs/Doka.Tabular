namespace Doka.Tabular;

/// <summary>Export binding of a <see cref="RowMap" /> for an application type.</summary>
/// <typeparam name="TSource">The application type.</typeparam>
[PublicAPI]
public sealed class RowExportMap<TSource>
{
    internal RowExportMap(
        RowMap map,
        IReadOnlyDictionary<int, Func<TSource, object?>> bindings
    )
    {
        Map = map;
        Bindings = bindings;
    }

    internal RowMap Map { get; }

    internal IReadOnlyDictionary<int, Func<TSource, object?>> Bindings { get; }
}
