using System.Collections.ObjectModel;

namespace Doka.Tabular;

/// <summary>The records of one import row of a <see cref="RowMap" />.</summary>
[PublicAPI]
public sealed class TabularRow
{
    private readonly RowMap _map;

    internal TabularRow(
        RowMap map,
        IReadOnlyList<object> items
    )
    {
        _map = map;

        // WHY: The row owns its list of records; the view keeps a cast back to a list from changing it.
        Items = new ReadOnlyCollection<object>(items as IList<object> ?? [.. items]);
    }

    /// <summary>Gets all records of the row in the order of the <c>Add</c> calls.</summary>
    public IReadOnlyList<object> Items { get; }

    /// <summary>Gets the record of a role; the same instance as in <see cref="Items" />.</summary>
    /// <typeparam name="T">The role type.</typeparam>
    /// <param name="role">A role of the row map that produced this row.</param>
    /// <returns>The record.</returns>
    /// <exception cref="ArgumentException">The role belongs to another row map.</exception>
    public T Get<T>(
        TabularRole<T> role
    )
    {
        ArgumentNullException.ThrowIfNull(role);
        if (role.Ordinal >= _map.Roles.Count
            || !ReferenceEquals(_map.Roles[role.Ordinal].Identity, role))
        {
            throw new ArgumentException("The role belongs to another row map.", nameof(role));
        }

        return (T)Items[role.Ordinal];
    }
}
