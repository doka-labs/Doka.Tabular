using System.Numerics;

namespace Doka.Tabular;

internal static partial class NumberRules
{
    /// <summary>
    /// The number a text accepted by the parser denotes, read from its own digits along the grammar of the parser:
    /// leading white space, sign, parenthesis, and currency symbol; then digits with the decimal and group separators;
    /// then an exponent after <c>E</c> or <c>e</c> with its sign. The currency symbol is only taken where the parser
    /// takes it, before or after the digits, never out of them. A text without a digit, such as the symbol of infinity
    /// or NaN, and an exponent beyond the range of a scale denote no number.
    /// </summary>
    /// <remarks>
    /// WHY: The parser of the culture confirmed the text but rounds it; this reads the same digits exactly. The order of
    /// the checks follows <c>Number.TryParseNumber</c> of .NET with <see cref="NumberStyles.Any" />: the currency
    /// separators always apply, the number separators only before a currency symbol.
    /// https://github.com/dotnet/runtime/blob/release/10.0/src/libraries/Common/src/System/Number.Parsing.Common.cs
    /// </remarks>
    internal static ExactDecimal? DigitsOf(
        string text,
        NumberFormatInfo format,
        bool negative
    )
    {
        var position = LeadingEnd(text, format, out var currencySeen);
        var (mantissa, digits, fraction, end) = DigitsFrom(text, position, format, currencySeen);
        if (digits == 0)
        {
            return null;
        }

        var exponent = Exponent(text, end, format);
        var scale = exponent - fraction;

        return scale < int.MinValue || scale > int.MaxValue
            ? null
            : new ExactDecimal(negative, mantissa, (int)scale);
    }

    /// <summary>
    /// The position after the leading part of the text: white space, sign, parenthesis, and currency symbol.
    /// </summary>
    private static int LeadingEnd(
        string text,
        NumberFormatInfo format,
        out bool currencySeen
    )
    {
        var position = 0;
        var signSeen = false;
        currencySeen = false;

        // WHY: The states decide what a character is: after a sign or a parenthesis a sign character can only be the
        // currency symbol, and white space after a sign without a currency symbol ends the leading part, as in the
        // parser.
        while (position < text.Length)
        {
            if (IsParserWhite(text[position])
                && !(signSeen && !currencySeen && format.NumberNegativePattern != 2))
            {
                position++;
            }
            else if (!signSeen
                && Matches(text, position, format.PositiveSign) is var positive and > 0)
            {
                position += positive;
                signSeen = true;
            }
            else if (!signSeen
                && MatchesNegativeSign(text, position, format) is var negativeSign and > 0)
            {
                position += negativeSign;
                signSeen = true;
            }
            else if (!signSeen
                && text[position] == '(')
            {
                position++;
                signSeen = true;
            }
            else if (!currencySeen
                && Matches(text, position, format.CurrencySymbol) is var symbol and > 0)
            {
                position += symbol;
                currencySeen = true;
            }
            else
            {
                break;
            }
        }

        return position;
    }

    /// <summary>
    /// The digits with the decimal and group separators from <paramref name="position" />, their count, the count of
    /// fraction digits, and the position after them.
    /// </summary>
    private static (BigInteger Mantissa, int Digits, int Fraction, int End) DigitsFrom(
        string text,
        int position,
        NumberFormatInfo format,
        bool currencySeen
    )
    {
        var mantissa = BigInteger.Zero;
        var digits = 0;
        var fraction = 0;
        var inFraction = false;
        while (position < text.Length)
        {
            if (text[position] is >= '0' and <= '9')
            {
                mantissa = mantissa * 10 + (text[position] - '0');
                digits++;
                fraction += inFraction
                    ? 1
                    : 0;

                position++;
            }
            else if (!inFraction
                && Separator(
                    text,
                    position,
                    format.CurrencyDecimalSeparator,
                    format.NumberDecimalSeparator,
                    currencySeen) is var decimalSeparator and > 0)
            {
                inFraction = true;
                position += decimalSeparator;
            }
            else if (digits > 0
                && !inFraction
                && Separator(
                    text,
                    position,
                    format.CurrencyGroupSeparator,
                    format.NumberGroupSeparator,
                    currencySeen) is var groupSeparator and > 0)
            {
                position += groupSeparator;
            }
            else
            {
                break;
            }
        }

        return (mantissa, digits, fraction, position);
    }

    /// <summary>The exponent after the digits; zero when no <c>E</c> with digits follows, as for a currency symbol.</summary>
    private static BigInteger Exponent(
        string text,
        int position,
        NumberFormatInfo format
    )
    {
        if (position >= text.Length
            || text[position] is not ('E' or 'e'))
        {
            return BigInteger.Zero;
        }

        position++;
        var negative = false;
        if (Matches(text, position, format.PositiveSign) is var positive and > 0)
        {
            position += positive;
        }
        else if (MatchesNegativeSign(text, position, format) is var negativeSign and > 0)
        {
            position += negativeSign;
            negative = true;
        }

        var exponent = BigInteger.Zero;
        var digits = 0;
        for (; position < text.Length && text[position] is >= '0' and <= '9'; position++)
        {
            exponent = exponent * 10 + (text[position] - '0');
            digits++;
        }

        if (digits == 0)
        {
            return BigInteger.Zero;
        }

        return negative
            ? -exponent
            : exponent;
    }

    /// <summary>The length of the currency separator at the position, or of the number one before a currency symbol.</summary>
    private static int Separator(
        string text,
        int position,
        string currency,
        string number,
        bool currencySeen
    ) => Matches(text, position, currency) is var length and > 0
        ? length
        : currencySeen
            ? 0
            : Matches(text, position, number);

    /// <summary>
    /// The length of the negative sign at the position; the parser also takes a hyphen for a culture whose negative
    /// sign is another minus character.
    /// </summary>
    private static int MatchesNegativeSign(
        string text,
        int position,
        NumberFormatInfo format
    ) => Matches(text, position, format.NegativeSign) is var length and > 0
        ? length
        : position < text.Length
        && text[position] == '-'
        && format.NegativeSign is
        [
            (char)0x2012
            or (char)0x207B
            or (char)0x208B
            or (char)0x2212
            or (char)0x2796
            or (char)0xFE63
            or (char)0xFF0D,
        ]
            ? 1
            : 0;

    /// <summary>
    /// The length of the symbol at the position, or zero; like the parser, a space in the text stands for a no-break or
    /// narrow no-break space of the symbol.
    /// </summary>
    private static int Matches(
        string text,
        int position,
        string symbol
    )
    {
        if (symbol.Length == 0
            || position + symbol.Length > text.Length)
        {
            return 0;
        }

        for (var index = 0; index < symbol.Length; index++)
        {
            var actual = text[position + index];
            var expected = symbol[index];
            if (actual != expected
                && !(expected is (char)0x00A0 or (char)0x202F && actual == ' '))
            {
                return 0;
            }
        }

        return symbol.Length;
    }

    /// <summary>White space as the parser of .NET takes it: the space and the control characters tab to carriage return.</summary>
    private static bool IsParserWhite(
        char character
    ) => character is ' ' or >= (char)0x09 and <= (char)0x0D;
}
