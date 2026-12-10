namespace Doka.Tabular;

internal sealed record ComposeNode(
    ComposeMember Compose,
    IReadOnlyList<FlatField> Parts
) : NodeMember(Compose);
