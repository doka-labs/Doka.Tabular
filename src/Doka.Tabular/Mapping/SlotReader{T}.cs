namespace Doka.Tabular;

internal sealed class SlotReader<T> : SlotReader
{
    private readonly PathReader<T> _path;

    public SlotReader(
        PathReader<T> path
    )
    {
        _path = path;
    }

    public override void Read(
        object? root,
        ValueSlot slot
    )
    {
        var typed = (ValueSlot<T>)slot;
        typed.Value = _path(root, out var missing);
        typed.IsMissing = missing;
    }
}
