namespace Doka.Tabular;

/// <summary>Builds a <see cref="RowMap" />.</summary>
[PublicAPI]
public sealed class RowMapBuilder
{
    private readonly List<(MapModel Model, EmbeddingSettings Embedding, object Identity)> _roles = [];

    internal RowMapBuilder() { }

    /// <summary>Adds a built map as a role of the row.</summary>
    /// <typeparam name="T">The type of the map.</typeparam>
    /// <param name="map">The map; it stays unchanged.</param>
    /// <param name="configure">Configures index offset, prefixes, and import-only use of this role.</param>
    /// <returns>A typed handle that belongs to this row map only.</returns>
    public TabularRole<T> Add<T>(
        TabularMap<T> map,
        Action<TabularEmbeddingBuilder<T>>? configure = null
    )
    {
        ArgumentNullException.ThrowIfNull(map);
        var embedding = new EmbeddingSettings();
        configure?.Invoke(new TabularEmbeddingBuilder<T>(embedding));
        var role = new TabularRole<T>(_roles.Count);
        _roles.Add((map.Model, embedding.Clone(), role));

        return role;
    }

    /// <summary>Validates and builds the row map.</summary>
    /// <returns>The row map.</returns>
    /// <exception cref="TabularConfigurationException">
    /// Keys collide across roles, written fixed headers are equal after trimming and ignoring case, or no role was added.
    /// </exception>
    public RowMap Build()
    {
        var roles = _roles
            .Select((role, index) => new RowRole(index, role.Model, role.Embedding.Clone(), role.Identity))
            .ToList();

        List<TabularError> errors = [];
        if (roles.Count == 0)
        {
            errors.Add(TabularError.Configuration("A row map needs at least one role."));
        }

        List<FlatField> fields = [];

        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var roleIndex = 0; roleIndex < roles.Count; roleIndex++)
        {
            var role = roles[roleIndex];
            MapStructureValidator.AddUnknownTargets(role.Model, role.Embedding, null, errors);
            MapFlattening.Flatten(role.Model, null, EmbeddingContext.Root.Enter(role.Embedding, string.Empty), fields);
        }

        HeaderText.AddIndistinct(
            fields
                .Where(field => field.IsExported)
                .Select(field => (field, HeaderText.Fixed(field))),
            errors);

        // WHY: Each duplicate group adds one configuration error; a query would hide that side effect.
        // ReSharper disable once LoopCanBeConvertedToQuery
        foreach (var group in fields
            .GroupBy(field => field.Key)
            .Where(group => group.Count() > 1))
        {
            errors.Add(
                TabularError.Configuration(
                    $"The key {group.Key} is used by more than one role or field; keys must be unique across the row map.",
                    new TabularErrorLocation { ColumnKey = group.Key }));
        }

        if (errors.Count > 0)
        {
            throw new TabularConfigurationException(errors);
        }

        return new RowMap(roles);
    }
}
