namespace Doka.Tabular;

/// <summary>Source key of a map: rows with equal converted key values in one sheet are all rejected.</summary>
/// <typeparam name="T">The mapped type.</typeparam>
[PublicAPI]
public sealed class TabularSourceKey<T> : TabularSourceKey
{
    internal TabularSourceKey(
        IReadOnlyList<SourceKeyPart> parts,
        object? role = null
    ) : base(typeof(T), parts, role) { }

    internal TabularSourceKey<T> ForRole(
        TabularRole<T> role
    ) => new(Parts, role);
}
