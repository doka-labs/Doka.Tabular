namespace Doka.Tabular;

/// <summary>One part column of a composed value.</summary>
/// <typeparam name="TPart">The part type.</typeparam>
[PublicAPI]
public sealed class TabularComposeField<TPart>
{
    internal TabularComposeField(
        ComposePart part
    )
    {
        Part = part;
    }

    internal ComposePart Part { get; }
}
