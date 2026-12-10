namespace Doka.Tabular;

/// <summary>One mapped member of a node: a column, a composed value with its parts, or a nested record.</summary>
internal sealed record MemberPlan(
    MapMember Member,
    ValueSlot Slot,
    FieldReader? Reader,
    IReadOnlyList<FieldReader>? Parts,
    ValueSlot[]? PartSlots,
    NodePlan? Nested
);
