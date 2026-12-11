namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Write target with the entity type, for values of the entity used by other targets of the row.</summary>
/// <typeparam name="TDto">The record type.</typeparam>
/// <typeparam name="TEntity">The entity type.</typeparam>
[PublicAPI]
public sealed class TabularWriteTarget<TDto, TEntity> : TabularWriteTarget<TDto>
    where TEntity : class
{
    internal TabularWriteTarget(
        TargetView view,
        TabularSourceKey<TDto>? sourceKey
    ) : base(view, sourceKey) { }

    /// <summary>
    /// Describes the actual value of an entity property of this target in the same row, also a database-generated
    /// value. A new entity is saved within the transaction before the value is read.
    /// </summary>
    /// <typeparam name="TValue">The value type.</typeparam>
    /// <param name="role">The role this target is bound to.</param>
    /// <param name="value">Reads the value from the entity, for example <c>user => user.Id</c>.</param>
    /// <returns>The value handle for <c>valueFrom</c> and <see cref="TabularTargetValues.Get{TValue}" />.</returns>
    public TabularTargetValue<TValue> Value<TValue>(
        TabularRole<TDto> role,
        Expression<Func<TEntity, TValue>> value
    ) => TargetValueFactory.Create(View.Definition, role, value);

    private protected override TabularWriteTarget<TDto> With(
        TargetView view
    ) => new TabularWriteTarget<TDto, TEntity>(view, Key);
}
