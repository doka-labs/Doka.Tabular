namespace Doka.Tabular;

/// <summary>Entry point for building column maps.</summary>
[PublicAPI]
public static class TabularMap
{
    /// <summary>Starts a map for <typeparamref name="T" />.</summary>
    /// <typeparam name="T">The mapped type.</typeparam>
    /// <returns>A new builder.</returns>
    public static TabularMapBuilder<T> For<T>() => new();
}
