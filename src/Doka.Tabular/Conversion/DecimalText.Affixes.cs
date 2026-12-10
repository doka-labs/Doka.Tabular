namespace Doka.Tabular;

internal static partial class DecimalText
{
    /// <summary>
    /// Removes the affixes of the negative or the positive pattern of the culture; spaces around the affix characters
    /// may differ from those the culture writes.
    /// </summary>
    private static Pattern TryStripPattern(
        ref ReadOnlySpan<char> body,
        NumberAffixes affixes
    )
    {
        if (TryStripAffixes(ref body, affixes.NegativePrefix, affixes.NegativeSuffix))
        {
            return Pattern.Negative;
        }

        return TryStripAffixes(ref body, affixes.PositivePrefix, affixes.PositiveSuffix)
            ? Pattern.Positive
            : Pattern.None;
    }

    private static bool TryStripAffixes(
        ref ReadOnlySpan<char> body,
        string prefix,
        string suffix
    )
    {
        var start = 0;
        var end = body.Length;
        if (!TryMatchPrefix(body, prefix, ref start)
            || !TryMatchSuffix(body[start..], suffix, ref end, start))
        {
            return false;
        }

        body = body[start..end];

        return true;
    }

    private static bool TryMatchPrefix(
        ReadOnlySpan<char> body,
        string prefix,
        ref int position
    )
    {
        foreach (var character in prefix)
        {
            while (position < body.Length
                && Array.IndexOf(s_spaces, body[position]) >= 0)
            {
                position++;
            }

            if (position >= body.Length
                || body[position] != character)
            {
                return false;
            }

            position++;
        }

        while (prefix.Length > 0
            && position < body.Length
            && Array.IndexOf(s_spaces, body[position]) >= 0)
        {
            position++;
        }

        return true;
    }

    private static bool TryMatchSuffix(
        ReadOnlySpan<char> rest,
        string suffix,
        ref int end,
        int offset
    )
    {
        var position = rest.Length;
        for (var index = suffix.Length - 1; index >= 0; index--)
        {
            while (position > 0
                && Array.IndexOf(s_spaces, rest[position - 1]) >= 0)
            {
                position--;
            }

            if (position == 0
                || rest[position - 1] != suffix[index])
            {
                return false;
            }

            position--;
        }

        while (suffix.Length > 0
            && position > 0
            && Array.IndexOf(s_spaces, rest[position - 1]) >= 0)
        {
            position--;
        }

        end = offset + position;

        return true;
    }

    /// <summary>Removes the percent sign or currency symbol the style requires.</summary>
    private static bool TryStripStyle(
        ref ReadOnlySpan<char> body,
        NumberTextStyle style,
        NumberFormatInfo format,
        out string? problem
    )
    {
        problem = null;

        // WHY: The branches test the style together with an affix check that changes the body; a switch would hide that.
        // ReSharper disable once ConvertIfStatementToSwitchStatement
        if (style == NumberTextStyle.Percent
            && !TryStripAffix(ref body, format.PercentSymbol))
        {
            problem = "The text does not contain the percent sign of the culture.";
        }
        else if (style == NumberTextStyle.Currency
            && !TryStripAffix(ref body, format.CurrencySymbol))
        {
            problem = "The text does not contain the currency symbol of the culture.";
        }

        return problem is null;
    }

    private static bool TryStripAffix(
        ref ReadOnlySpan<char> body,
        string symbol
    )
    {
        if (symbol.Length == 0)
        {
            return false;
        }

        if (body.StartsWith(symbol, StringComparison.Ordinal))
        {
            body = TrimSpaces(body[symbol.Length..]);

            return true;
        }

        if (body.EndsWith(symbol, StringComparison.Ordinal))
        {
            body = TrimSpaces(body[..^symbol.Length]);

            return true;
        }

        return false;
    }
}
