namespace Doka.Tabular;

/// <summary>
/// Checks enum inputs against their declared members; a cast number would otherwise act as some member wherever the
/// value is compared or switched on.
/// </summary>
internal static class DefinedEnum
{
    /// <summary>Throws when an argument is not a declared member of its enum.</summary>
    /// <param name="value">The argument.</param>
    /// <param name="paramName">The name of the argument.</param>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value" /> is not a declared member.</exception>
    public static void ThrowIfUndefined<TEnum>(
        TEnum value,
        [CallerArgumentExpression(nameof(value))] string? paramName = null
    )
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                value,
                $"The value is not a member of {typeof(TEnum).Name}.");
        }
    }

    /// <summary>Describes a setting that is not a declared member of its enum.</summary>
    /// <param name="value">The setting.</param>
    /// <param name="name">The name of the setting.</param>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    /// <returns>The text of the configuration error; <see langword="null" /> for a declared value.</returns>
    public static string? Problem<TEnum>(
        TEnum value,
        string name
    )
        where TEnum : struct, Enum => Enum.IsDefined(value)
        ? null
        : $"{name} has the undefined value {value}.";

    /// <summary>Describes a setting that is set but not a declared member of its enum.</summary>
    /// <param name="value">The setting; <see langword="null" /> is unset and valid.</param>
    /// <param name="name">The name of the setting.</param>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    /// <returns>The text of the configuration error; <see langword="null" /> for an unset or declared value.</returns>
    public static string? Problem<TEnum>(
        TEnum? value,
        string name
    )
        where TEnum : struct, Enum => value is { } set
        ? Problem(set, name)
        : null;
}
