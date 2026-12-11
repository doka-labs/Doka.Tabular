namespace Doka.Tabular;

/// <summary>
/// Converts one built-in type between cells and values without boxing. Instances are immutable and shared, except
/// for enum converters, which are built per call.
/// </summary>
/// <typeparam name="T">The converted type.</typeparam>
internal abstract class ValueConverter<T> : ValueConverter
{
    /// <summary>Converts trimmed, non-empty text.</summary>
    protected abstract ReadStatus TryRead(
        ReadOnlySpan<char> text,
        FieldSettings settings,
        ConversionContext context,
        out T value,
        out ConversionFailure failure
    );

    /// <summary>Converts a native Excel number or Boolean cell.</summary>
    /// <summary>
    /// Converts the text of a text cell; the default reads its span. A converter whose result is the text itself
    /// overrides this to keep a string that the cell already holds.
    /// </summary>
    public virtual ReadStatus TryReadText(
        ReadOnlyMemory<char> text,
        FieldSettings settings,
        ConversionContext context,
        out T value,
        out ConversionFailure failure
    ) => TryRead(text.Span, settings, context, out value, out failure);

    public virtual ReadStatus TryReadNative(
        in SourceCell cell,
        FieldSettings settings,
        ConversionContext context,
        out T value,
        out ConversionFailure failure
    )
    {
        value = default!;
        failure = ConversionFailure.Unsupported("The cell type is not allowed for this field.");

        return ReadStatus.Failed;
    }

    /// <summary>
    /// Reads a native number cell the export is about to write through the import of this converter, so the check of
    /// the export cannot differ from what the import reads: zone, rounding, unit, and date system alike.
    /// </summary>
    protected bool TryReadBackNative(
        double number,
        string? numberFormat,
        FieldSettings settings,
        ConversionContext context,
        out T value
    ) => TryReadNative(
            SourceCell.FromNumber(number, NumberFormats.Classify(0, numberFormat ?? "General")),
            settings,
            context,
            out value,
            out _)
        == ReadStatus.Value;

    /// <summary>Appends the text of a non-null value to <paramref name="output" />.</summary>
    protected abstract bool TryWriteText(
        T value,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        out ConversionFailure failure
    );

    /// <summary>Formats a non-null value for Excel; the default is a text cell.</summary>
    public virtual bool TryWriteExcel(
        T value,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        out OutputCell cell,
        out ConversionFailure failure
    ) => TryWriteCell(value, settings, context, output, out cell, out failure);

    /// <summary>Appends the text of a value and returns it as a text cell.</summary>
    public bool TryWriteCell(
        T value,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        out OutputCell cell,
        out ConversionFailure failure
    )
    {
        var start = output.Length;
        if (!TryWriteText(value, settings, context, output, out failure))
        {
            output.Truncate(start);
            cell = OutputCell.Empty;

            return false;
        }

        cell = IsFreeText(value, settings)
            ? OutputCell.FromFreeText(output.Slice(start))
            : OutputCell.FromText(output.Slice(start));

        return true;
    }

    /// <summary>
    /// Gets whether the written text of <paramref name="value" /> is free text: the text of a text value or a label,
    /// not the formatted text of a number, date, time, or identifier. The default is formatted text.
    /// </summary>
    protected virtual bool IsFreeText(
        T value,
        FieldSettings settings
    ) => false;

    protected static ReadStatus Read(
        T result,
        out T value,
        out ConversionFailure failure
    )
    {
        value = result;
        failure = default;

        return ReadStatus.Value;
    }

    protected static ReadStatus Fail(
        ConversionFailure reason,
        out T value,
        out ConversionFailure failure
    )
    {
        value = default!;
        failure = reason;

        return ReadStatus.Failed;
    }
}
