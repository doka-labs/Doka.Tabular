namespace Doka.Tabular;

/// <summary>One constructor argument: a member slot, or the default value of an optional parameter.</summary>
internal sealed record CreatorArgument(
    int? Slot,
    Type? SlotType,
    object? DefaultValue
);
