namespace Doka.Tabular;

/// <summary>How the value of one output column is read: directly, or as a part of a composed member.</summary>
internal sealed record ColumnSource(
    int Role,
    SlotReader? Reader,
    int ComposeGroup
);
