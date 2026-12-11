namespace Doka.Tabular;

/// <summary>Constants of the tracing integration.</summary>
[PublicAPI]
public static class TabularDiagnostics
{
    /// <summary>Name of the <see cref="ActivitySource" />: <c>Doka.Tabular</c>.</summary>
    public const string ActivitySourceName = "Doka.Tabular";

    internal static ActivitySource Source { get; } = new(ActivitySourceName);
}
