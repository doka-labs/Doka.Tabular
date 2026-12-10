namespace Doka.Tabular;

/// <summary>Source key for duplicate detection; created with <see cref="TabularMap{T}.Key{TKey}" />.</summary>
[PublicAPI]
public abstract class TabularSourceKey
{
    private protected TabularSourceKey(
        Type itemType,
        IReadOnlyList<SourceKeyPart> parts,
        object? role
    )
    {
        ItemType = itemType;
        Parts = parts;
        Role = role;
    }

    internal Type ItemType { get; }

    internal IReadOnlyList<SourceKeyPart> Parts { get; }

    /// <summary>Gets the role of a row map the key applies to; <see langword="null" /> for the first role of the type.</summary>
    internal object? Role { get; }
}
