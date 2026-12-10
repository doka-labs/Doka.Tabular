namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>
/// Immutable match between import records and entities. It also supplies the source key: equal keys in several records
/// of one sheet reject all of them.
/// </summary>
/// <typeparam name="TDto">The record type.</typeparam>
/// <typeparam name="TEntity">The entity type.</typeparam>
[PublicAPI]
public sealed class TabularMatch<TDto, TEntity>
    where TEntity : class
{
    internal TabularMatch(
        IReadOnlyList<MatchPart> parts,
        bool uniqueKey
    )
    {
        Parts = parts;
        UniqueKey = uniqueKey;
        SourceKey = new TabularSourceKey<TDto>(
            parts
                .Select(part => part.SourceKeyPart)
                .ToArray());
    }

    /// <summary>Gets the source key of the DTO fields of all pairs.</summary>
    public TabularSourceKey<TDto> SourceKey { get; }

    internal IReadOnlyList<MatchPart> Parts { get; }

    internal bool UniqueKey { get; }
}
