namespace Doka.Tabular;

internal sealed class SourceKeyPart<TKey> : SourceKeyPart
{
    private readonly IEqualityComparer<TKey> _comparer;

    public SourceKeyPart(
        TabularPropertyPath path,
        IEqualityComparer<TKey> comparer
    ) : base(path)
    {
        _comparer = comparer;
    }

    [RequiresDynamicCode("The key reader is compiled from an expression tree at run time.")]
    [RequiresUnreferencedCode("The key reader binds the key property by reflection.")]
    public override KeyColumn CreateColumn(
        Type itemType
    )
    {
        var property = itemType.GetProperty(Path.Value)
            ?? throw new InvalidOperationException($"The property {Path.Value} does not exist on {itemType.Name}.");

        return new KeyColumn<TKey>(Accessors.Path<TKey>([property]), _comparer);
    }
}
