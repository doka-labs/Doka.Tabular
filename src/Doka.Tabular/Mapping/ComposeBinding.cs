namespace Doka.Tabular;

/// <summary>The typed read and write functions of a composed member.</summary>
internal abstract class ComposeBinding
{
    public abstract ValueKind Kind { get; }

    /// <summary>Combines the part slots into the member slot.</summary>
    public abstract void Read(
        ValueSlot[] parts,
        ValueSlot target
    );

    /// <summary>Splits the member value into the part slots.</summary>
    public abstract void Write(
        ValueSlot source,
        ValueSlot[] parts
    );
}
