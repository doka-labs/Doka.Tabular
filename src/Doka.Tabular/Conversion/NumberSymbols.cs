namespace Doka.Tabular;

/// <summary>The decimal and group symbols of a culture for one number style, with its currency or percent patterns.</summary>
internal readonly record struct NumberSymbols(
    string Decimal,
    string Group,
    int[] GroupSizes,
    NumberAffixes? Affixes
)
{
    public static NumberSymbols Of(
        NumberFormatInfo format,
        NumberTextStyle style
    ) => style switch
    {
        NumberTextStyle.Currency => new NumberSymbols(
            format.CurrencyDecimalSeparator,
            format.CurrencyGroupSeparator,
            format.CurrencyGroupSizes,
            NumberAffixes.Of(amount => amount.ToString("C0", format))),

        // WHY: The P format writes with the percent separators, which can differ from the number ones.
        NumberTextStyle.Percent => new NumberSymbols(
            format.PercentDecimalSeparator,
            format.PercentGroupSeparator,
            format.PercentGroupSizes,
            NumberAffixes.Of(amount => (amount / 100m).ToString("P0", format))),
        _ => new NumberSymbols(
            format.NumberDecimalSeparator,
            format.NumberGroupSeparator,
            format.NumberGroupSizes,
            null),
    };

    /// <summary>Gets whether a group separator, distinct from the decimal separator, starts at the position.</summary>
    public bool IsGroupSeparatorAt(
        ReadOnlySpan<char> body,
        int position
    ) => Group.Length > 0
        && !string.Equals(Group, Decimal, StringComparison.Ordinal)
        && body[position..]
            .StartsWith(Group, StringComparison.Ordinal);
}
