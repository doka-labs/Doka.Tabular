namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>
/// The actual value of an entity property of another target in the same row, also a database-generated value. Created
/// with <c>Value</c> on a write or lookup target.
/// </summary>
/// <typeparam name="TValue">The value type.</typeparam>
[PublicAPI]
public sealed class TabularTargetValue<TValue> : TabularTargetValue
{
    internal TabularTargetValue(
        TargetDefinition target,
        object role,
        Func<object, object?> read
    ) : base(target, role, read) { }
}
