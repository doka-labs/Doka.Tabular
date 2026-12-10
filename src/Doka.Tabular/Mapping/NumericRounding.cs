namespace Doka.Tabular;

internal sealed record NumericRounding(
    int? Decimals,
    int? SignificantDigits,
    MidpointRounding Mode
);
