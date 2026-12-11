namespace Doka.Tabular;

/// <summary>Why a value could not be converted; the message is a fixed text without source values.</summary>
internal readonly record struct ConversionFailure(
    TabularErrorCode Code,
    string Message
)
{
    public static ConversionFailure InvalidFormat(
        string message
    ) => new(TabularErrorCodes.Conversion.InvalidFormat, message);

    public static ConversionFailure OutOfRange(
        string message
    ) => new(TabularErrorCodes.Conversion.OutOfRange, message);

    public static ConversionFailure PrecisionLoss(
        string message
    ) => new(TabularErrorCodes.Conversion.PrecisionLoss, message);

    public static ConversionFailure Unsupported(
        string message
    ) => new(TabularErrorCodes.Conversion.UnsupportedValue, message);
}
