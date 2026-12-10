namespace Doka.Tabular;

internal sealed record FieldMask(
    MaskMode Mode,
    int VisibleCount,
    char MaskCharacter
);
