using System.Reflection;

namespace Doka.Tabular;

internal sealed class ComposeMember : MapMember
{
    public ComposeMember(
        PropertyInfo property,
        IReadOnlyList<ComposePart> parts,
        ComposeBinding binding
    ) : base(property, binding.Kind)
    {
        Parts = parts;
        Binding = binding;
        IsNullable = Nullability.IsNullable(property);
    }

    public IReadOnlyList<ComposePart> Parts { get; }

    /// <summary>Gets whether the composed property accepts <see langword="null" /> from the read function.</summary>
    public bool IsNullable { get; }

    public ComposeBinding Binding { get; }
}
