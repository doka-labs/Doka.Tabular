using System.Linq.Expressions;

namespace Doka.Tabular;

/// <summary>
/// Immutable column map of <typeparamref name="T" /> for import and export. A built map can be used concurrently by
/// several calls; everything that belongs to a run lives in the call.
/// </summary>
/// <typeparam name="T">The mapped type.</typeparam>
[PublicAPI]
public sealed class TabularMap<T>
{
    internal TabularMap(
        MapModel model
    )
    {
        Model = model;
    }

    internal MapModel Model { get; }

    /// <summary>Declares a source key for duplicate detection within one call, passed as import option <c>SourceKey</c>.</summary>
    /// <typeparam name="TKey">Type of the mapped key property.</typeparam>
    /// <param name="property">The mapped property.</param>
    /// <param name="comparer">Comparer of converted values; the default is type equality, for text ordinal.</param>
    /// <returns>The key; the map itself is not changed.</returns>
    /// <exception cref="ArgumentException">The property is not mapped by this map.</exception>
    public TabularSourceKey<T> Key<TKey>(
        Expression<Func<T, TKey>> property,
        IEqualityComparer<TKey>? comparer = null
    )
    {
        var info = PropertyExpressions.Direct(property);
        if (Model.Members.All(member => member.Name != info.Name))
        {
            throw new ArgumentException($"The property {info.Name} is not mapped.", nameof(property));
        }

        var effectiveComparer = comparer ?? DefaultComparer<TKey>();

        return new TabularSourceKey<T>(
        [
            new SourceKeyPart<TKey>(TabularPropertyPath.Of(info.Name), effectiveComparer),
        ]);
    }

    private static IEqualityComparer<TKey> DefaultComparer<TKey>() => typeof(TKey) == typeof(string)
        ? (IEqualityComparer<TKey>)StringComparer.Ordinal
        : EqualityComparer<TKey>.Default;
}
