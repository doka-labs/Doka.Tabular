using System.Numerics;

namespace Doka.Tabular;

internal static partial class NumberRules
{
    private const int ExcelSignificantDigits = 15;

    /// <summary>The smallest positive number of an Excel worksheet.</summary>
    private const double ExcelSmallestNumber = 2.22507385850721E-308;

    private static readonly NumberTextStyle[] s_writtenStyles =
        [NumberTextStyle.Plain, NumberTextStyle.Currency, NumberTextStyle.Percent];

    public static IEnumerable<string> CommonProblems<TValue>(
        FieldSettings settings,
        bool isInteger,
        bool isFloating
    )
        where TValue : struct, IFormattable
    {
        if (settings.ExportFormat is { } exportFormat
            && (!CanFormat<TValue>(exportFormat) || (isFloating && IsHexSpecifier(exportFormat))))
        {
            yield return $"The export format {exportFormat} is no valid .NET format of {typeof(TValue).Name}.";
        }

        if (isInteger && settings.NumericRounding is not null)
        {
            yield return "Integers do not accept rounding.";
        }

        if (settings.NumericRounding is { Decimals: not null, SignificantDigits: not null })
        {
            yield return "Rounding uses either decimal places or significant digits, not both.";
        }

        if (!isFloating
            && settings.AllowNonFiniteValues)
        {
            yield return "Only floating-point fields have NaN and infinity; NonFiniteValues has no effect here.";
        }
    }

    // WHY: .NET 11 writes binary floating point values in hexadecimal with the specifier X, which .NET 10 rejects as
    // a format. The number parser of a culture does not read that text back, so every export would fail with a
    // precision loss; the specifier stays an invalid export format on every target framework.
    // https://learn.microsoft.com/dotnet/core/whats-new/dotnet-11/libraries#floating-point-hex-formatting-and-parsing
    private static bool IsHexSpecifier(
        string format
    ) => format.Length > 0
        && format[0] is 'X' or 'x'
        && !format
            .AsSpan(1)
            .ContainsAnyExceptInRange('0', '9');

    private static bool CanFormat<TValue>(
        string format
    )
        where TValue : struct, IFormattable
    {
        try
        {
            _ = default(TValue).ToString(format, CultureInfo.InvariantCulture);

            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static ExactDecimal ApplyRounding(
        ExactDecimal value,
        NumericRounding? rounding
    ) => rounding switch
    {
        { Decimals: { } decimals } => value.RoundToDecimals(decimals, rounding.Mode),
        { SignificantDigits: { } digits } => value.RoundToSignificantDigits(digits, rounding.Mode),
        _ => value,
    };

    public static bool TryParse(
        ReadOnlySpan<char> text,
        FieldSettings settings,
        ConversionContext context,
        bool exponentByDefault,
        out ParsedNumberText parsed,
        out ConversionFailure failure
    )
    {
        failure = default;
        var format = context.CultureFor(settings)
            .NumberFormat;

        if (!DecimalText.TryParse(
            text,
            format,
            context.SymbolsFor(format, settings.TextStyle),
            settings.TextStyle,
            out parsed,
            out var problem))
        {
            failure = ConversionFailure.InvalidFormat(problem ?? "The text is not a number.");

            return false;
        }

        if (parsed.HadExponent
            && !exponentByDefault
            && !settings.AllowExponent)
        {
            failure = ConversionFailure.InvalidFormat("An exponent is not allowed for this field.");

            return false;
        }

        return true;
    }

    /// <summary>Appends the plain text of a value in the text style of the field.</summary>
    public static void WritePlain(
        ExactDecimal value,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output
    )
    {
        var culture = context.CultureFor(settings);
        switch (settings.TextStyle)
        {
            case NumberTextStyle.Percent:
                // WHY: The import reads the percent separators of the culture, which can differ from the number ones.
                (value with { Exponent = value.Exponent + 2 }).WritePlain(
                    output,
                    culture.NumberFormat,
                    context.SymbolsFor(culture.NumberFormat, NumberTextStyle.Percent)
                        .Decimal);

                output.Append(culture.NumberFormat.PercentSymbol);
                break;
            case NumberTextStyle.Currency:
                // WHY: The import reads the currency separators of the culture, which can differ from the number ones.
                output.Append(culture.NumberFormat.CurrencySymbol);
                value.WritePlain(
                    output,
                    culture.NumberFormat,
                    context.SymbolsFor(culture.NumberFormat, NumberTextStyle.Currency)
                        .Decimal);

                break;
            case NumberTextStyle.Plain:
            default:
                value.WritePlain(output, culture);
                break;
        }
    }

    /// <summary>
    /// Appends the value in the export format and checks that the text still denotes <paramref name="expected" />.
    /// </summary>
    public static bool TryWriteWithExportFormat<TValue>(
        TValue value,
        ExactDecimal expected,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        out ConversionFailure failure
    )
        where TValue : ISpanFormattable, INumberBase<TValue>
    {
        var start = output.Length;
        var parsed = TryFormatted(value, settings, context, output, start);

        return Accepted(
            parsed is { } exact
                ? Equal(exact, expected)
                : DenotesExactly(expected, settings, context, output, start),
            output,
            start,
            out failure);
    }

    /// <summary>
    /// Writes a binary floating point value with the export format; the text must read back into the same value of
    /// the type, as for native numbers, not into its shortest decimal.
    /// </summary>
    public static bool TryWriteFloatWithExportFormat<TFloat>(
        TFloat value,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        out ConversionFailure failure
    )
        where TFloat : IFloatingPointIeee754<TFloat>
    {
        var start = output.Length;
        var parsed = TryFormatted(value, settings, context, output, start);

        return Accepted(
            parsed is { } exact
                ? exact.ToFloat<TFloat>() == value
                : ReadsBackAsFloat(value, settings, context, output, start),
            output,
            start,
            out failure);
    }

    /// <summary>
    /// Whether a written text the plain, currency, and percent forms do not cover, such as a negative amount in
    /// parentheses or with a trailing sign, denotes exactly the value. The number parser of the culture only confirms
    /// the form and the sign: it rounds digits beyond its type, and a format can write such digits as literals, so the
    /// number is taken from the digits of the text itself.
    /// </summary>
    private static bool DenotesExactly(
        ExactDecimal expected,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        int start
    )
    {
        var culture = context.CultureFor(settings);
        var text = output.Written(start);

        // WHY: double accepts every length of digits, so integers beyond the decimal range keep their check.
        return double.TryParse(text, NumberStyles.Any, culture, out var parsed)
            && DigitsOf(text.ToString(), culture.NumberFormat, negative: double.IsNegative(parsed)) is { } written
            && Equal(written, expected);
    }

    /// <summary>
    /// Whether a written text the plain, currency, and percent forms do not cover reads back as the same binary
    /// floating point value with the culture's number parser; for these types the parser rounding to the same value is
    /// the contract.
    /// </summary>
    private static bool ReadsBackAsFloat<TValue>(
        TValue value,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        int start
    )
        where TValue : INumberBase<TValue> => TValue.TryParse(
            output.Written(start),
            NumberStyles.Any,
            context.CultureFor(settings),
            out var parsed)
        && parsed == value;

    /// <summary>
    /// Appends the value with the export format and parses it back as plain, currency or percent text of the culture;
    /// <see langword="null" /> when the text is no number in any of them. The input profile of the field plays no
    /// part, since an export format is no template for reading.
    /// </summary>
    private static ExactDecimal? TryFormatted<TValue>(
        TValue value,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        int start
    )
        where TValue : ISpanFormattable
    {
        var culture = context.CultureFor(settings);
        output.AppendFormatted(value, settings.ExportFormat, culture);
        var format = culture.NumberFormat;
        foreach (var style in s_writtenStyles)
        {
            if (DecimalText.TryParse(
                output.Written(start),
                format,
                context.SymbolsFor(format, style),
                style,
                out var parsed,
                out _))
            {
                return parsed.Value;
            }
        }

        return null;
    }

    private static bool Accepted(
        bool accepted,
        TextBuffer output,
        int start,
        out ConversionFailure failure
    )
    {
        failure = default;
        if (accepted)
        {
            return true;
        }

        output.Truncate(start);
        failure = ConversionFailure.PrecisionLoss("The export format changes the value; rounding is required.");

        return false;
    }

    private static bool Equal(
        ExactDecimal left,
        ExactDecimal right
    )
    {
        var a = left.Normalize();
        var b = right.Normalize();

        return a.Mantissa == b.Mantissa && a.Exponent == b.Exponent && (a.Negative == b.Negative || a.Mantissa.IsZero);
    }

    /// <summary>A native Excel number; the value must keep at most 15 significant digits and round-trip.</summary>
    public static bool TryExcelNumber(
        double number,
        ExactDecimal exact,
        FieldSettings settings,
        out OutputCell cell,
        out ConversionFailure failure
    )
    {
        cell = OutputCell.Empty;
        failure = default;

        // WHY: Excel worksheets do not hold IEEE subnormal numbers; values below the smallest worksheet number
        // become zero.
        // https://learn.microsoft.com/office/client-developer/excel/excel-worksheet-and-expression-evaluation
        if (number != 0
            && Math.Abs(number) < ExcelSmallestNumber)
        {
            failure = ConversionFailure.OutOfRange(
                "The value is below the smallest native Excel number; use ExcelAsText() or rounding.");

            return false;
        }

        if (exact.SignificantDigits > ExcelSignificantDigits
            || double.IsInfinity(number))
        {
            failure = ConversionFailure.PrecisionLoss(
                "The value has more than 15 significant digits and cannot be written as a native Excel number; use ExcelAsText() or rounding.");

            return false;
        }

        // WHY: Reading a native number back uses its shortest round-trip decimal text, so 0.1m survives as 0.1.
        if (!Equal(ShortestOf(number), exact))
        {
            failure = ConversionFailure.PrecisionLoss("The value cannot be stored exactly as a native Excel number.");

            return false;
        }

        cell = OutputCell.FromNumber(number, settings.ExcelNumberFormat);

        return true;
    }

    /// <summary>Shortest decimal expansion that round-trips the value in its own type.</summary>
    public static ExactDecimal ShortestOf<TFloat>(
        TFloat value
    )
        where TFloat : ISpanFormattable
    {
        Span<char> text = stackalloc char[32];
        value.TryFormat(text, out var written, "R", CultureInfo.InvariantCulture);
        return DecimalText.TryParseInvariant(text[..written], out var parsed)
            ? parsed.Value
            : throw new UnreachableException("The round-trip text of a finite double is a number.");
    }
}
