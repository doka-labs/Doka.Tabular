namespace Doka.Tabular;

internal sealed class GuidConverter : ValueConverter<Guid>
{
    private const string AllFormats = "DNBPX";

    public override ExcelWidthClass WidthClass => ExcelWidthClass.Guid;

    public override IEnumerable<string> ValidateSettings(
        FieldSettings settings
    )
    {
        if (settings.GuidInputFormats is { } input
            && !input.All(format => AllFormats.Contains(char.ToUpperInvariant(format), StringComparison.Ordinal)))
        {
            yield return "Guid input formats are limited to the letters D, N, B, P, and X.";
        }

        if (settings.GuidOutputFormat is { } output
            && (output.Length != 1 || !AllFormats.Contains(char.ToUpperInvariant(output[0]), StringComparison.Ordinal)))
        {
            yield return "The Guid output format is one of the letters D, N, B, P, and X.";
        }
    }

    protected override ReadStatus TryRead(
        ReadOnlySpan<char> text,
        FieldSettings settings,
        ConversionContext context,
        out Guid value,
        out ConversionFailure failure
    )
    {
        // WHY: Guid.TryParseExact trims by itself; text that still has surrounding spaces comes from a field whose
        // trimming is off and must not be accepted.
        if (!text.IsEmpty
            && (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1])))
        {
            return Fail(
                ConversionFailure.InvalidFormat("The text is not a Guid in an accepted format."),
                out value,
                out failure);
        }

        var formats = (settings.GuidInputFormats ?? AllFormats).AsSpan();
        for (var index = 0; index < formats.Length; index++)
        {
            if (Guid.TryParseExact(text, formats.Slice(index, 1), out var parsed))
            {
                return Read(parsed, out value, out failure);
            }
        }

        return Fail(
            ConversionFailure.InvalidFormat("The text is not a Guid in an accepted format."),
            out value,
            out failure);
    }

    protected override bool TryWriteText(
        Guid value,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        out ConversionFailure failure
    )
    {
        failure = default;
        output.AppendFormatted(value, settings.GuidOutputFormat ?? "D", CultureInfo.InvariantCulture);

        return true;
    }
}
