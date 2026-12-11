namespace Doka.Tabular;

internal sealed class ComposeBinding<TValue, T1, T2, T3, T4> : ComposeBinding
{
    private readonly Func<T1, T2, T3, T4, TValue> _read;
    private readonly Func<TValue, (T1, T2, T3, T4)> _write;

    public ComposeBinding(
        Func<T1, T2, T3, T4, TValue> read,
        Func<TValue, (T1, T2, T3, T4)> write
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
        ((ValueSlot<T3>)parts[2]).Value,
        ((ValueSlot<T4>)parts[3]).Value);

    public override void Write(
        ValueSlot source,
        ValueSlot[] parts
    )
    {
        var (first, second, third, fourth) = _write(((ValueSlot<TValue>)source).Value);
        ((ValueSlot<T1>)parts[0]).Value = first;
        ((ValueSlot<T2>)parts[1]).Value = second;
        ((ValueSlot<T3>)parts[2]).Value = third;
        ((ValueSlot<T4>)parts[3]).Value = fourth;
    }
}
