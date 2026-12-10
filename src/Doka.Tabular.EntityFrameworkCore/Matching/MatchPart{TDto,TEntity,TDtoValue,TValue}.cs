using System.Reflection;
using System.Runtime.CompilerServices;

namespace Doka.Tabular.EntityFrameworkCore;

internal sealed class MatchPart<TDto, TEntity, TDtoValue, TValue> : MatchPart
{
    // WHY: The field is resolved once per closed type; the typed lookup keeps it visible to trimming.
    // ReSharper disable once StaticMemberInGenericType
    private static readonly FieldInfo s_value = typeof(StrongBox<TValue>).GetField(nameof(StrongBox<>.Value))!;

    private readonly IEqualityComparer<TValue> _comparer;
    private readonly Func<TDto, TDtoValue> _dto;
    private readonly Func<TEntity, TValue> _entity;
    private readonly Func<TDtoValue, TValue>? _toValue;

    public MatchPart(
        PropertyInfo dtoProperty,
        PropertyInfo entityProperty,
        TabularTargetValue? valueFrom,
        Func<TDto, TDtoValue> dto,
        Func<TEntity, TValue> entity,
        IEqualityComparer<TValue> comparer,
        SourceKeyPart sourceKeyPart
    ) : base(dtoProperty, entityProperty, valueFrom, sourceKeyPart)
    {
        _dto = dto;
        _entity = entity;
        _comparer = comparer;

        // WHY: A pair that takes its value from an earlier target never reads the record value.
        if (valueFrom is null)
        {
            var value = Expression.Parameter(typeof(TDtoValue), "value");
            _toValue = Expression
                .Lambda<Func<TDtoValue, TValue>>(Expression.Convert(value, typeof(TValue)), value)
                .Compile();
        }
    }

    public override IStrongBox CreateHolder() => new StrongBox<TValue>();

    public override Expression Condition(
        ParameterExpression entity,
        IStrongBox holder
    ) => Expression.Equal(
        Expression.Property(entity, EntityProperty),
        Expression.Field(Expression.Constant(holder), s_value));

    public override bool Stage(
        object dto,
        TabularTargetValues values,
        IStrongBox holder
    )
    {
        var typed = (StrongBox<TValue>)holder;

        // WHY: The pattern binds the checked non-null value; inlining would read the field or property again.
        // ReSharper disable once InlineTemporaryVariable
        if (ValueFrom is { } from)
        {
            var shared = values.Get(from);
            typed.Value = (TValue)shared!;

            return shared is not null;
        }

        var value = _dto((TDto)dto);
        if (value is null)
        {
            return false;
        }

        typed.Value = _toValue!(value);

        return true;
    }

    public override bool Matches(
        object entity,
        IStrongBox holder
    ) => _comparer.Equals(_entity((TEntity)entity), ((StrongBox<TValue>)holder).Value!);
}
