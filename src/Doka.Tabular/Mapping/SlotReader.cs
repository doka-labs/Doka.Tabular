namespace Doka.Tabular;

/// <summary>Reads the value of a property path of the export root into a slot.</summary>
internal abstract class SlotReader
{
    public abstract void Read(
        object? root,
        ValueSlot slot
    );
}
