namespace Doka.Tabular;

/// <summary>
/// Combination of several independent maps read from one row; each import row yields one <see cref="TabularRow" />.
/// </summary>
[PublicAPI]
public sealed class RowMap
{
    internal RowMap(
        IReadOnlyList<RowRole> roles
    )
    {
        Roles = roles;
    }

    internal IReadOnlyList<RowRole> Roles { get; }

    /// <summary>Starts a row map.</summary>
    /// <returns>A new builder.</returns>
    public static RowMapBuilder Create() => new();

    /// <summary>Starts an export binding of the roles to properties of an application type.</summary>
    /// <typeparam name="TSource">The application type of the exported rows.</typeparam>
    /// <returns>A new binding builder.</returns>
    public RowExportMapBuilder<TSource> From<TSource>() => new(this);
}
