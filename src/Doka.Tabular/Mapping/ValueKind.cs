using System.Reflection;

namespace Doka.Tabular;

/// <summary>The type of a member value; creates the slots that hold it and the readers that fill them.</summary>
internal abstract class ValueKind
{
    public abstract Type Type { get; }

    public abstract ValueSlot CreateSlot();

    /// <summary>Stores a created nested record in a slot of this type.</summary>
    public abstract void Assign(
        ValueSlot slot,
        object? value
    );

    /// <summary>A reader of a property path of the export root into a slot of this type.</summary>
    [RequiresDynamicCode("The path reader is compiled from an expression tree at run time.")]
    [RequiresUnreferencedCode("The path reader binds the mapped properties by reflection.")]
    public abstract SlotReader CreateReader(
        IReadOnlyList<PropertyInfo> path
    );
}
