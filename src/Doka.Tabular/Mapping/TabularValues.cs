namespace Doka.Tabular;

/// <summary>
/// Values of the mapped properties of the record being created, passed to a factory. The values are valid during the
/// factory call.
/// </summary>
/// <typeparam name="T">The mapped type.</typeparam>
[PublicAPI]
public sealed class TabularValues<T>
{
    private readonly RecordValues _values;

    internal TabularValues(
        RecordValues values
    )
    {
        _values = values;
    }

    /// <summary>Gets the converted value of a prepared field.</summary>
    /// <typeparam name="TValue">The property type.</typeparam>
    /// <param name="field">The field prepared by <see cref="TabularFields{T}.Of{TValue}" /> of this map.</param>
    /// <returns>The value.</returns>
    public TValue Get<TValue>(
        TabularField<T, TValue> field
    ) => _values.Get<TValue>(field.Ordinal);
}
