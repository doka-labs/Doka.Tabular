namespace Doka.Tabular;

internal sealed record NestedNode : NodeMember
{
    public NestedNode(
        NestedMember nested,
        MapNode node
    ) : base(nested)
    {
        Node = node;
    }

    public MapNode Node { get; }
}
