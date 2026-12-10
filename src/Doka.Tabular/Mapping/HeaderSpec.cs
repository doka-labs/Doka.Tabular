namespace Doka.Tabular;

/// <summary>Header text sources of one field: an override, or prefixes plus the field's own header.</summary>
internal sealed record HeaderSpec(
    string? Override,
    IReadOnlyList<HeaderPrefix> Prefixes,
    string? Fixed,
    string? TranslationKey
);
