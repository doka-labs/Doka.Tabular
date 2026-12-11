namespace Doka.Tabular;

/// <summary>
/// One formatted output value. CSV writers use <see cref="Text" />; Excel writers use the native kind. The text
/// may be a view into the row buffer of the export and is valid until the next row is formatted.
/// <see cref="IsFreeText" /> marks the text of a string, character, or rune value, a label of an enum or Boolean
/// value, and a null text, as opposed to the text a formatter writes for a number, date, time, or identifier.
/// </summary>
internal readonly record struct OutputCell(
    OutputKind Kind,
    ReadOnlyMemory<char> Text,
    double Number,
    bool Boolean,
    string? NumberFormat,
    bool IsFreeText
)
{
    public static OutputCell Empty { get; } = new(OutputKind.Empty, default, 0, false, null, false);

    public static OutputCell FromText(
        ReadOnlyMemory<char> text
    ) => new(OutputKind.Text, text, 0, false, null, false);

    public static OutputCell FromFreeText(
        ReadOnlyMemory<char> text
    ) => new(OutputKind.Text, text, 0, false, null, true);

    public static OutputCell FromNumber(
        double number,
        string? numberFormat
    ) => new(OutputKind.Number, default, number, false, numberFormat, false);

    public static OutputCell FromBoolean(
        bool value
    ) => new(
        OutputKind.Boolean,
        value
            ? "true".AsMemory()
            : "false".AsMemory(),
        0,
        value,
        null,
        false);
}
