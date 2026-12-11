namespace Doka.Tabular;

/// <summary>
/// The current value of one field or member of the record being imported or exported. A plan owns its slots
/// exclusively and reuses them for every record, so no value is boxed or kept in a dictionary.
/// </summary>
internal abstract class ValueSlot
{
    /// <summary>Gets or sets whether an intermediate object of the export path is null, so the value is absent.</summary>
    public bool IsMissing { get; set; }

    /// <summary>Gets whether the slot holds <see langword="null" />.</summary>
    public abstract bool HoldsNull { get; }

    /// <summary>Marks the value absent and sets it to the default of its type, as a path reader does.</summary>
    public abstract void SetMissing();
}
