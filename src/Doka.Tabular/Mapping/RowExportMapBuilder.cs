using System.Linq.Expressions;

namespace Doka.Tabular;

/// <summary>Binds the roles of a <see cref="RowMap" /> to properties of an application type for export.</summary>
/// <typeparam name="TSource">The application type.</typeparam>
[PublicAPI]
public sealed class RowExportMapBuilder<TSource>
{
    private readonly Dictionary<int, Func<TSource, object?>> _bindings = [];
    private readonly RowMap _map;

    internal RowExportMapBuilder(
        RowMap map
    )
    {
        _map = map;
    }

    /// <summary>Binds a role to the property that holds its record.</summary>
    /// <typeparam name="T">The role type.</typeparam>
    /// <param name="role">The role.</param>
    /// <param name="property">Selects the record of the role from the source.</param>
    /// <returns>This builder.</returns>
    public RowExportMapBuilder<TSource> Bind<T>(
        TabularRole<T> role,
        Expression<Func<TSource, T>> property
    )
    {
        ArgumentNullException.ThrowIfNull(role);
        ArgumentNullException.ThrowIfNull(property);
        if (role.Ordinal >= _map.Roles.Count
            || !ReferenceEquals(_map.Roles[role.Ordinal].Identity, role))
        {
            throw new ArgumentException("The role belongs to another row map.", nameof(role));
        }

        var compiled = property.Compile();
        _bindings[role.Ordinal] = source => compiled(source);

        return this;
    }

    /// <summary>Builds the export binding.</summary>
    /// <returns>The binding.</returns>
    /// <exception cref="TabularConfigurationException">A role is not bound.</exception>
    public RowExportMap<TSource> Build()
    {
        var missing = _map
            .Roles
            .Where(role => !_bindings.ContainsKey(role.Ordinal) && !role.Embedding.IsImportOnly)
            .ToList();

        if (missing.Count > 0)
        {
            throw new TabularConfigurationException(
                missing
                    .Select(role
                        => TabularError.Configuration(
                            $"The role {role.Ordinal + 1} ({role.Model.Type.Name}) is not bound."))
                    .ToArray());
        }

        return new RowExportMap<TSource>(_map, new Dictionary<int, Func<TSource, object?>>(_bindings));
    }
}
