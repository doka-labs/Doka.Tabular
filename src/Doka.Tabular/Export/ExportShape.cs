namespace Doka.Tabular;

/// <summary>What one exported source object provides: the roles and how to reach their records.</summary>

// ReSharper disable once UnusedTypeParameter
// WHY: The type parameter ties a shape to the plan and source of the same record type at compile time.
internal sealed class ExportShape<TSource>
{
    private ExportShape(
        IReadOnlyList<ExportRole> roles
    )
    {
        Roles = roles;
    }

    public IReadOnlyList<ExportRole> Roles { get; }

    public static ExportShape<T> ForMap<T>(
        TabularMap<T> map
    ) => new([new ExportRole(map.Model, null, source => source)]);

    public static ExportShape<TabularRow> ForRowMap(
        RowMap map
    ) => new(
        map
            .Roles
            .Select(role => new ExportRole(
                role.Model,
                role.Embedding,
                source => ((TabularRow)source).Items[role.Ordinal]))
            .ToArray());

    public static ExportShape<T> ForRowExport<T>(
        RowExportMap<T> map
    ) => new(
        map
            .Map
            .Roles
            .Where(role => map.Bindings.ContainsKey(role.Ordinal))
            .Select(role => new ExportRole(
                role.Model,
                role.Embedding,
                source => map
                    .Bindings[role.Ordinal]((T)source)))
            .ToArray());
}
