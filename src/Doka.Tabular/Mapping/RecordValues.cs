namespace Doka.Tabular;

/// <summary>The converted member values of one record for a factory, read from the slots of the node.</summary>
/// <summary>
/// The member values of the record being created, read by member ordinal. One instance belongs to one plan and is
/// reused for every record.
/// </summary>
internal sealed class RecordValues
{
    private readonly int[] _positions;
    private readonly ValueSlot[] _slots;
    private object? _typed;

    /// <param name="positions">The slot position of every member ordinal of the model, -1 for members not imported.</param>
    /// <param name="slots">The member slots of the plan.</param>
    public RecordValues(
        int[] positions,
        ValueSlot[] slots
    )
    {
        _positions = positions;
        _slots = slots;
    }

    /// <summary>The value of the member with <paramref name="ordinal" />; the plan has checked that it is imported.</summary>
    public TValue Get<TValue>(
        int ordinal
    ) => ((ValueSlot<TValue>)_slots[_positions[ordinal]]).Value;

    /// <summary>The typed view passed to a factory, created once per plan.</summary>
    public TabularValues<T> Typed<T>() => (TabularValues<T>)(_typed ??= new TabularValues<T>(this));
}
