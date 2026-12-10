namespace Doka.Tabular;

/// <summary>One map inside the flattened tree, with the path of its property.</summary>
internal sealed record MapNode(
    MapModel Model,
    TabularPropertyPath? Path,
    IReadOnlyList<NodeMember> Members
);
