using System.Reflection;

namespace Doka.Tabular;

internal sealed class ValueKind<T> : ValueKind
{
    public static ValueKind<T> Instance { get; } = new();

    public override Type Type => typeof(T);

    public override ValueSlot CreateSlot() => new ValueSlot<T>();

    public override void Assign(
        ValueSlot slot,
        object? value
    ) => ((ValueSlot<T>)slot).Value = (T)value!;

    [RequiresDynamicCode("The path reader is compiled from an expression tree at run time.")]
    [RequiresUnreferencedCode("The path reader binds the mapped properties by reflection.")]
    public override SlotReader CreateReader(
        IReadOnlyList<PropertyInfo> path
    ) => new SlotReader<T>(Accessors.Path<T>(path));
}
