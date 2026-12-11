namespace Doka.Tabular;

/// <summary>The generic steps that the codec binds once per closed field type.</summary>
internal static class Stages
{
    public static T Same<T>(
        T value
    ) => value;

    public static T? ToNullable<T>(
        T value
    )
        where T : struct => value;

    public static T FromNullable<T>(
        T? value
    )
        where T : struct => value.GetValueOrDefault();

    /// <summary>Whether a value is present; a value type is always present.</summary>
    public static bool IsPresent<T>(
        T value
    ) => value is not null;
}
