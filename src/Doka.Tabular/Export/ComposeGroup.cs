namespace Doka.Tabular;

/// <summary>One composed member of a role: the reader of its value and the slots of its parts.</summary>
internal sealed record ComposeGroup(
    int Role,
    ComposeMember Compose,
    SlotReader Reader,
    ValueSlot Value,
    ValueSlot[] Parts
);
