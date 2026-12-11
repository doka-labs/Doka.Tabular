namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Non-generic part of <see cref="TabularTargetValue{TValue}" />.</summary>
[PublicAPI]
public abstract class TabularTargetValue
{
    private protected TabularTargetValue(
        TargetDefinition target,
        object role,
        Func<object, object?> read
    )
    {
        Target = target;
        Role = role;
        Read = read;
    }

    internal TargetDefinition Target { get; }

    internal object Role { get; }

    internal Func<object, object?> Read { get; }
}
