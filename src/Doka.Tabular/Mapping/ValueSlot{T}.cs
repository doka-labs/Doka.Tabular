namespace Doka.Tabular;

internal sealed class ValueSlot<T> : ValueSlot
{
    public T Value { get; set; } = default!;

    public override bool HoldsNull => Value is null;

    public override void SetMissing()
    {
        IsMissing = true;
        Value = default!;
    }
}
