namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>
/// The match queries of one write session. Target definitions are shared by calls, so the mutable key holders belong
/// to the session that writes the rows.
/// </summary>
internal sealed class MatchQueries
{
    private readonly Dictionary<TargetDefinition, MatchQuery> _queries = [];

    public MatchQuery For(
        TargetDefinition definition
    )
    {
        if (!_queries.TryGetValue(definition, out var query))
        {
            query = definition.CreateQuery();
            _queries[definition] = query;
        }

        return query;
    }
}
