namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Collects the pairs of a match. Every pair assigns one DTO field to one entity property; nothing is derived from names.</summary>
/// <typeparam name="TDto">The record type.</typeparam>
/// <typeparam name="TEntity">The entity type.</typeparam>
[PublicAPI]
public sealed class TabularMatchBuilder<TDto, TEntity>
    where TEntity : class
{
    private readonly TabularMap<TDto> _map;
    private readonly List<MatchPart> _parts = [];
    private bool _uniqueKey;

    internal TabularMatchBuilder(
        TabularMap<TDto> map
    )
    {
        _map = map;
    }

    /// <summary>Adds a pair compared with <paramref name="comparer" />.</summary>
    /// <typeparam name="TValue">The common value type.</typeparam>
    /// <param name="dto">The mapped DTO property.</param>
    /// <param name="entity">The entity property.</param>
    /// <param name="comparer">
    /// Comparer of the values; the default is type equality, for text ordinal. It checks the candidates the database
    /// found with the column collation, so it can narrow the match but not widen it.
    /// </param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentException">A property is not accessed directly, the DTO property is not mapped, or the entity property is already paired.</exception>
    public TabularMatchBuilder<TDto, TEntity> Part<TValue>(
        Expression<Func<TDto, TValue>> dto,
        Expression<Func<TEntity, TValue>> entity,
        IEqualityComparer<TValue>? comparer = null
    ) => Add(dto, entity, null, comparer);

    /// <summary>
    /// Adds a pair whose value comes from another target of the same row, for example a database-generated id. The DTO
    /// field is part of the source key; the entity property is compared with the value of <paramref name="valueFrom" />.
    /// </summary>
    /// <typeparam name="TDtoValue">Type of the DTO property.</typeparam>
    /// <typeparam name="TValue">Type of the entity property and the value.</typeparam>
    /// <param name="dto">The mapped DTO property that references the other record in the file.</param>
    /// <param name="entity">The entity property.</param>
    /// <param name="valueFrom">The value of another target, created with <c>Value</c>.</param>
    /// <param name="comparer">
    /// Comparer of the values; the default is type equality, for text ordinal. It checks the candidates the database
    /// found with the column collation, so it can narrow the match but not widen it.
    /// </param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentException">A property is not accessed directly, the DTO property is not mapped, or the entity property is already paired.</exception>
    public TabularMatchBuilder<TDto, TEntity> Part<TDtoValue, TValue>(
        Expression<Func<TDto, TDtoValue>> dto,
        Expression<Func<TEntity, TValue>> entity,
        TabularTargetValue<TValue> valueFrom,
        IEqualityComparer<TValue>? comparer = null
    )
    {
        ArgumentNullException.ThrowIfNull(valueFrom);

        return Add(dto, entity, valueFrom, comparer);
    }

    /// <summary>Declares that the pairs cover a unique key or unique index instead of the primary key.</summary>
    /// <returns>This builder.</returns>
    public TabularMatchBuilder<TDto, TEntity> UseUniqueKey()
    {
        _uniqueKey = true;

        return this;
    }

    /// <summary>Builds the immutable match.</summary>
    /// <returns>The match.</returns>
    /// <exception cref="InvalidOperationException">No pair was added.</exception>
    public TabularMatch<TDto, TEntity> Build()
    {
        if (_parts.Count == 0)
        {
            throw new InvalidOperationException("A match needs at least one pair.");
        }

        return new TabularMatch<TDto, TEntity>([.. _parts], _uniqueKey);
    }

    private TabularMatchBuilder<TDto, TEntity> Add<TDtoValue, TValue>(
        Expression<Func<TDto, TDtoValue>> dto,
        Expression<Func<TEntity, TValue>> entity,
        TabularTargetValue<TValue>? valueFrom,
        IEqualityComparer<TValue>? comparer
    )
    {
        var dtoProperty = PropertyExpressions.Direct(dto);
        var entityProperty = PropertyExpressions.Direct(entity);
        if (_map.Model.Members.All(member => member.Name != dtoProperty.Name))
        {
            throw new ArgumentException($"The property {dtoProperty.Name} is not mapped.", nameof(dto));
        }

        if (_parts.Any(part => part.EntityProperty.Name == entityProperty.Name))
        {
            throw new ArgumentException(
                $"The entity property {entityProperty.Name} is already paired.",
                nameof(entity));
        }

        var effective = comparer
            ?? (typeof(TValue) == typeof(string)
                ? (IEqualityComparer<TValue>)StringComparer.Ordinal
                : EqualityComparer<TValue>.Default);

        var dtoComparer = typeof(TDtoValue) == typeof(string)
            ? (IEqualityComparer<TDtoValue>)StringComparer.Ordinal
            : EqualityComparer<TDtoValue>.Default;

        if (valueFrom is null
            && comparer is not null)
        {
            dtoComparer = (IEqualityComparer<TDtoValue>)comparer;
        }

        _parts.Add(
            new MatchPart<TDto, TEntity, TDtoValue, TValue>(
                dtoProperty,
                entityProperty,
                valueFrom,
                dto.Compile(),
                entity.Compile(),
                effective,
                new SourceKeyPart<TDtoValue>(TabularPropertyPath.Of(dtoProperty.Name), dtoComparer)));

        return this;
    }
}
