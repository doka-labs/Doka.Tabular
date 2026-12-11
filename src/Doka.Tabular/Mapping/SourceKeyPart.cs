namespace Doka.Tabular;

/// <summary>One property of a source key with its typed comparer.</summary>
internal abstract class SourceKeyPart
{
    protected SourceKeyPart(
        TabularPropertyPath path
    )
    {
        Path = path;
    }

    public TabularPropertyPath Path { get; }

    /// <summary>The typed key values of the rows of one table, read from the records of <paramref name="itemType" />.</summary>
    [RequiresDynamicCode("The key reader is compiled from an expression tree at run time.")]
    [RequiresUnreferencedCode("The key reader binds the key property by reflection.")]
    public abstract KeyColumn CreateColumn(
        Type itemType
    );
}
