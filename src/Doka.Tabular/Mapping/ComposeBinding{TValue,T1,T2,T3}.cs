namespace Doka.Tabular;

internal sealed class ComposeBinding<TValue, T1, T2, T3> : ComposeBinding
{
    private readonly Func<T1, T2, T3, TValue> _read;
    private readonly Func<TValue, (T1, T2, T3)> _write;

    public ComposeBinding(
        Func<T1, T2, T3, TValue> read,
        Func<TValue, (T1, T2, T3)> write
    )
    {
        _read = read;
        _write = write;
    }

    public override ValueKind Kind => ValueKind<TValue>.Instance;

    public override void Read(
        ValueSlot[] parts,
        ValueSlot target
    ) => ((ValueSlot<TValue>)target).Value = _read(
        ((ValueSlot<T1>)parts[0]).Value,
        ((ValueSlot<T2>)parts[1]).Value,
        ((ValueSlot<T3>)parts[2]).Value);

    public override void Write(
        ValueSlot source,
        ValueSlot[] parts
    )
    {
        var (first, second, third) = _write(((ValueSlot<TValue>)source).Value);
        ((ValueSlot<T1>)parts[0]).Value = first;
        ((ValueSlot<T2>)parts[1]).Value = second;
        ((ValueSlot<T3>)parts[2]).Value = third;
    }
}
