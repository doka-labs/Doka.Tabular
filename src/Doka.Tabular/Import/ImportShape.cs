namespace Doka.Tabular;

/// <summary>What one import row produces: the roles and how their records form the item.</summary>
internal sealed class ImportShape<TItem>
{
    private ImportShape(
        object map,
        IReadOnlyList<ShapeRole> roles,
        Func<IReadOnlyList<object>, TItem> combine,
        bool keepsItems
    )
    {
        Map = map;
        Roles = roles;
        Combine = combine;
        KeepsItems = keepsItems;
    }

    /// <summary>Gets whether the combined item keeps the list of role records, so each row needs its own list.</summary>
    public bool KeepsItems { get; }

    /// <summary>Gets the map of the call, a <see cref="TabularMap{T}" /> or a <see cref="RowMap" />.</summary>
    public object Map { get; }

    public IReadOnlyList<ShapeRole> Roles { get; }

    public Func<IReadOnlyList<object>, TItem> Combine { get; }

    public static ImportShape<T> ForMap<T>(
        TabularMap<T> map
    ) => new(map, [new ShapeRole(map.Model, null)], items => (T)items[0], keepsItems: false);

    public static ImportShape<TabularRow> ForRowMap(
        RowMap map
    ) => new(
        map,
        map
            .Roles
            .Select(role => new ShapeRole(role.Model, role.Embedding, role.Identity))
            .ToArray(),
        items => new TabularRow(map, items),
        keepsItems: true);
}
