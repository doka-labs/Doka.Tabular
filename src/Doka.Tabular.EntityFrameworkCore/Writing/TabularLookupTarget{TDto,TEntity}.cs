namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Read target with the entity type, for values of the found entity used by other targets of the row.</summary>
/// <typeparam name="TDto">The record type.</typeparam>
/// <typeparam name="TEntity">The entity type.</typeparam>
[PublicAPI]
public sealed class TabularLookupTarget<TDto, TEntity> : TabularLookupTarget<TDto>
    where TEntity : class
{
    internal TabularLookupTarget(
        TargetView view,
        TabularSourceKey<TDto> sourceKey
    ) : base(view)
    {
        LookupKey = sourceKey;
    }

    private TabularSourceKey<TDto> LookupKey { get; }

    /// <summary>Describes the value of an entity property of the found record in the same row.</summary>
    /// <typeparam name="TValue">The value type.</typeparam>
    /// <param name="role">The role this target is bound to.</param>
    /// <param name="value">Reads the value from the entity, for example <c>alias => alias.UserId</c>.</param>
    /// <returns>The value handle for <c>valueFrom</c> and <see cref="TabularTargetValues.Get{TValue}" />.</returns>
    public TabularTargetValue<TValue> Value<TValue>(
        TabularRole<TDto> role,
        Expression<Func<TEntity, TValue>> value
    ) => TargetValueFactory.Create(View.Definition, role, value);

    private protected override TabularLookupTarget<TDto> With(
        TargetView view
    ) => new TabularLookupTarget<TDto, TEntity>(view, LookupKey);
}
