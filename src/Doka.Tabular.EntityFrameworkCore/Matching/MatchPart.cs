using System.Reflection;
using System.Runtime.CompilerServices;

namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>One pair of a match; its key value is kept typed in a holder that a cached query reads.</summary>
internal abstract class MatchPart
{
    protected MatchPart(
        PropertyInfo dtoProperty,
        PropertyInfo entityProperty,
        TabularTargetValue? valueFrom,
        SourceKeyPart sourceKeyPart
    )
    {
        DtoProperty = dtoProperty;
        EntityProperty = entityProperty;
        ValueFrom = valueFrom;
        SourceKeyPart = sourceKeyPart;
    }

    public PropertyInfo DtoProperty { get; }

    public PropertyInfo EntityProperty { get; }

    public TabularTargetValue? ValueFrom { get; }

    public SourceKeyPart SourceKeyPart { get; }

    /// <summary>A new holder of the key value, read by a query as a parameter.</summary>
    public abstract IStrongBox CreateHolder();

    /// <summary>The comparison of the entity property with the holder value, for the query.</summary>
    public abstract Expression Condition(
        ParameterExpression entity,
        IStrongBox holder
    );

    /// <summary>Puts the key value of the row into the holder; <see langword="false" /> when it is empty.</summary>
    public abstract bool Stage(
        object dto,
        TabularTargetValues values,
        IStrongBox holder
    );

    /// <summary>Whether a found entity carries the key value of the holder under the comparer of the pair.</summary>
    public abstract bool Matches(
        object entity,
        IStrongBox holder
    );
}
