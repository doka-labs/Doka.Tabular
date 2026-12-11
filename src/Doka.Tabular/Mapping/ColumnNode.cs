namespace Doka.Tabular;

internal sealed record ColumnNode(
    ColumnMember Column,
    FlatField Field
) : NodeMember(Column);
