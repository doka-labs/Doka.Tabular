namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Entry point for matches between import records and entities.</summary>
[PublicAPI]
public static class TabularMatch
{
    /// <summary>Starts a match between records of <paramref name="map" /> and entities of <typeparamref name="TEntity" />.</summary>
    /// <typeparam name="TDto">The record type of the map.</typeparam>
    /// <typeparam name="TEntity">The entity type.</typeparam>
    /// <param name="map">The map whose records are matched; every DTO field of a pair must be mapped by it.</param>
    /// <returns>A new builder.</returns>
    public static TabularMatchBuilder<TDto, TEntity> For<TDto, TEntity>(
        TabularMap<TDto> map
    )
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(map);

        return new TabularMatchBuilder<TDto, TEntity>(map);
    }
}
