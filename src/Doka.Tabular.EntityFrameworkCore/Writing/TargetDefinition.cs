using Microsoft.EntityFrameworkCore.Metadata;

namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Immutable description of one target; shared by all views created with <c>WithOptions</c> or <c>WithImportLog</c>.</summary>
internal abstract class TargetDefinition
{
    private readonly Lock _gate = new();
    private readonly List<TabularTargetValue> _values = [];

    protected TargetDefinition(
        object database,
        TargetKind kind,
        IReadOnlyList<MatchPart> parts,
        bool uniqueKey,
        TabularWriteErrors errors,
        Type entityType
    )
    {
        Database = database;
        Kind = kind;
        Parts = parts;
        UniqueKey = uniqueKey;
        Errors = errors;
        EntityType = entityType;
    }

    public object Database { get; }

    protected TargetKind Kind { get; }

    /// <summary>Gets whether the target can write its entity; a lookup only finds it.</summary>
    public bool Writes => Kind != TargetKind.Lookup;

    public IReadOnlyList<MatchPart> Parts { get; }

    private bool UniqueKey { get; }

    public TabularWriteErrors Errors { get; }

    public Type EntityType { get; }

    public IReadOnlyList<TabularTargetValue> Values
    {
        get
        {
            lock (_gate)
            {
                return [.. _values];
            }
        }
    }

    public void AddValue(
        TabularTargetValue value
    )
    {
        lock (_gate)
        {
            _values.Add(value);
        }
    }

    /// <summary>Checks the entity type and the key coverage of the match against the model.</summary>
    public IEnumerable<TabularError> Check(
        DbContext context
    )
    {
        // WHY: The lookup by CLR type over the model needs no trimming annotation of the entity type, unlike
        // FindEntityType(Type); it finds the same entity type, which is never a shared-type entity here.
        var entityType = context
            .Model
            .GetEntityTypes()
            .FirstOrDefault(candidate => candidate.ClrType == EntityType && !candidate.HasSharedClrType);

        if (entityType is null)
        {
            yield return TabularError.Configuration($"The entity type {EntityType.Name} is not part of the model.");
            yield break;
        }

        if (Parts.Count == 0)
        {
            yield break;
        }

        var paired = Parts
            .Select(part => part.EntityProperty.Name)
            .ToHashSet(StringComparer.Ordinal);

        if (!UniqueKey)
        {
            if (entityType.FindPrimaryKey() is not { } primary
                || !Covers(primary.Properties))
            {
                yield return TabularError.Configuration(
                    $"The match of {EntityType.Name} must cover the primary key exactly; use UseUniqueKey for another unique key.");
            }

            yield break;
        }

        if (entityType
                .GetKeys()
                .All(key => !Covers(key.Properties))
            && entityType
                .GetIndexes()
                .All(index => !(index.IsUnique && index.GetFilter() is null && Covers(index.Properties))))
        {
            yield return TabularError.Configuration(
                $"The pairs of the match of {EntityType.Name} do not form a unique key or unfiltered unique index.");
        }

        yield break;

        // WHY: EF Core 11 types index members as IPropertyBase, and keys and indexes may use properties nested in a
        // complex type, whose names can repeat a property of the entity. The match pairs only properties of the
        // entity type itself, so a member of a complex type never covers it.
        // https://learn.microsoft.com/ef/core/what-is-new/ef-core-11.0/whatsnew#complex-types-keys-indexes
        bool Covers(
            IReadOnlyList<IReadOnlyPropertyBase> members
        ) => members.All(member => member.DeclaringType is IReadOnlyEntityType)
            && members
                .Select(member => member.Name)
                .ToHashSet(StringComparer.Ordinal)
                .SetEquals(paired);
    }

    /// <summary>The query state of the match for one write session.</summary>
    public abstract MatchQuery CreateQuery();

    public abstract Task<TargetStep> ApplyAsync(
        DbContext context,
        object dto,
        TabularTargetValues values,
        RowTracking tracking,
        MatchQueries queries,
        TabularErrorLocation location,
        CancellationToken cancellationToken
    );
}
