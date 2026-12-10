namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Values of other targets of the current row, passed to <c>create</c>.</summary>
[PublicAPI]
public sealed class TabularTargetValues
{
    private readonly Dictionary<TabularTargetValue, object?> _values = [];

    internal TabularTargetValues() { }

    /// <summary>Gets a value of a target that was written before in this row.</summary>
    /// <typeparam name="TValue">The value type.</typeparam>
    /// <param name="value">The value handle.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentException">The value belongs to a target that is not bound before this one.</exception>
    public TValue Get<TValue>(
        TabularTargetValue<TValue> value
    )
    {
        ArgumentNullException.ThrowIfNull(value);

        return _values.TryGetValue(value, out var result)
            ? (TValue)result!
            : throw new ArgumentException(
                "The value belongs to a target that is not bound before this one.",
                nameof(value));
    }

    internal object? Get(
        TabularTargetValue value
    ) => _values[value];

    internal void Set(
        TabularTargetValue value,
        object? result
    ) => _values[value] = result;
}
