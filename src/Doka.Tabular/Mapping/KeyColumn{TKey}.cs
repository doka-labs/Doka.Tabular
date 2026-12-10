namespace Doka.Tabular;

internal sealed class KeyColumn<TKey> : KeyColumn
{
    private readonly IEqualityComparer<TKey> _comparer;
    private readonly PathReader<TKey> _read;
    private readonly List<TKey> _values = [];
    private TKey _staged = default!;

    public KeyColumn(
        PathReader<TKey> read,
        IEqualityComparer<TKey> comparer
    )
    {
        _read = read;
        _comparer = comparer;
    }

    public override bool Stage(
        object item
    )
    {
        _staged = _read(item, out var missing);

        return !missing && Stages.IsPresent(_staged);
    }

    public override void Commit() => _values.Add(_staged);

    public override bool Equal(
        int left,
        int right
    ) => _comparer.Equals(_values[left], _values[right]);

    public override int Hash(
        int row
    ) => Stages.IsPresent(_values[row])
        ? _comparer.GetHashCode(_values[row]!)
        : 0;
}
