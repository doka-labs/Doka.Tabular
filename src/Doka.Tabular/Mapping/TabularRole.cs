namespace Doka.Tabular;

/// <summary>Typed handle of one role in a <see cref="RowMap" />.</summary>
/// <typeparam name="T">The type of the role's map.</typeparam>
[PublicAPI]
public sealed class TabularRole<T>
{
    internal TabularRole(
        int ordinal
    )
    {
        Ordinal = ordinal;
    }

    internal int Ordinal { get; }
}
