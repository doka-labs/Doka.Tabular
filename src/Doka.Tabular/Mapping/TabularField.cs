namespace Doka.Tabular;

/// <summary>A mapped property prepared by <see cref="TabularFields{T}.Of{TValue}" />.</summary>
/// <typeparam name="T">The mapped type.</typeparam>
/// <typeparam name="TValue">The property type.</typeparam>
[PublicAPI]
public sealed class TabularField<T, TValue>
{
    internal TabularField(
        int ordinal
    )
    {
        Ordinal = ordinal;
    }

    internal int Ordinal { get; }
}
