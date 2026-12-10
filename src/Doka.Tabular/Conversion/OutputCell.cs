namespace Doka.Tabular;

/// <summary>
/// One formatted output value. CSV writers use <see cref="Text" />; Excel writers use the native kind. The text
/// may be a view into the row buffer of the export and is valid until the next row is formatted.
/// </summary>
internal readonly record struct OutputCell(
    OutputKind Kind,
    ReadOnlyMemory<char> Text,
    double Number,
    bool Boolean,
    string? NumberFormat
)
{
    public static OutputCell Empty { get; } = new(OutputKind.Empty, default, 0, false, null);

    public static OutputCell FromText(
        ReadOnlyMemory<char> text
    ) => new(OutputKind.Text, text, 0, false, null);

    public static OutputCell FromNumber(
        double number,
        string? numberFormat
    ) => new(OutputKind.Number, default, number, false, numberFormat);

    public static OutputCell FromBoolean(
        bool value
    ) => new(
        OutputKind.Boolean,
        value
            ? "true".AsMemory()
            : "false".AsMemory(),
        0,
        value,
        null);
}
