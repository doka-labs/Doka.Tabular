using System.Runtime.InteropServices;

namespace Doka.Tabular;

internal sealed class StringConverter : ValueConverter<string>
{
    protected override ReadStatus TryRead(
        ReadOnlySpan<char> text,
        FieldSettings settings,
        ConversionContext context,
        out string value,
        out ConversionFailure failure
    ) => Read(Pad(text, settings), out value, out failure);

    public override ReadStatus TryReadText(
        ReadOnlyMemory<char> text,
        FieldSettings settings,
        ConversionContext context,
        out string value,
        out ConversionFailure failure
    )
    {
        // WHY: A shared string of a workbook is already a string; a cell that spans all of it is taken without a copy.
        if ((settings.Padding is null || text.Length >= settings.Padding.TotalWidth)
            && MemoryMarshal.TryGetString(text, out var whole, out var start, out var length)
            && start == 0
            && length == whole.Length)
        {
            return Read(whole, out value, out failure);
        }

        return TryRead(text.Span, settings, context, out value, out failure);
    }

    public override ReadStatus TryReadNative(
        in SourceCell cell,
        FieldSettings settings,
        ConversionContext context,
        out string value,
        out ConversionFailure failure
    )
    {
        // WHY: A Boolean cell stores 1 or 0; a text field reads it as the invariant TRUE or FALSE, the texts its source
        // value already uses, as it reads a number cell as its invariant number text and not as the display text.
        if (cell.Kind == CellKind.Boolean)
        {
            return Read(
                Pad(
                    cell.Boolean
                        ? "TRUE"
                        : "FALSE",
                    settings),
                out value,
                out failure);
        }

        if (cell.Kind != CellKind.Number
            || !double.IsFinite(cell.Number))
        {
            return base.TryReadNative(cell, settings, context, out value, out failure);
        }

        var output = context.Scratch;
        output.Clear();
        NumberRules
            .ShortestOf(cell.Number)
            .WritePlain(output, CultureInfo.InvariantCulture);

        return Read(Pad(output.Written(0), settings), out value, out failure);
    }

    protected override bool TryWriteText(
        string value,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        out ConversionFailure failure
    )
    {
        failure = default;
        if (settings.Padding is { } padding
            && value.Length < padding.TotalWidth)
        {
            output.Append(padding.PaddingCharacter, padding.TotalWidth - value.Length);
        }

        output.Append(value);

        return true;
    }

    protected override bool IsFreeText(
        string value,
        FieldSettings settings
    ) => true;

    public override bool TryWriteExcel(
        string value,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        out OutputCell cell,
        out ConversionFailure failure
    )
    {
        // WHY: Unpadded text is the value itself, so the cell refers to the string instead of copying it.
        if (settings.Padding is null)
        {
            failure = default;
            cell = OutputCell.FromFreeText(value.AsMemory());

            return true;
        }

        return TryWriteCell(value, settings, context, output, out cell, out failure);
    }

    /// <summary>The text padded to the width of the field; text at or above the width is unchanged.</summary>
    internal static string Pad(
        ReadOnlySpan<char> text,
        FieldSettings settings
    )
    {
        if (settings.Padding is not var (width, paddingCharacter)
            || text.Length >= width)
        {
            return text.ToString();
        }

        var buffer = width <= 256
            ? stackalloc char[width]
            : new char[width];

        buffer[..(width - text.Length)]
            .Fill(paddingCharacter);

        text.CopyTo(buffer[(width - text.Length)..]);

        return new string(buffer);
    }
}
