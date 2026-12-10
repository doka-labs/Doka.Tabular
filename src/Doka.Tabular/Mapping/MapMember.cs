using System.Reflection;

namespace Doka.Tabular;

internal abstract class MapMember
{
    protected MapMember(
        PropertyInfo property,
        ValueKind kind
    )
    {
        Property = property;
        Kind = kind;
    }

    public PropertyInfo Property { get; }

    /// <summary>Gets the typed slot factory of the member value.</summary>
    public ValueKind Kind { get; }

    public string Name => Property.Name;

    public Type ValueType => Property.PropertyType;
}
