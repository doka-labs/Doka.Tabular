namespace Doka.Tabular;

internal sealed class CharConverter : ValueConverter<char>
{
    protected override ReadStatus TryRead(
        ReadOnlySpan<char> text,
        FieldSettings settings,
        ConversionContext context,
        out char value,
        out ConversionFailure failure
    ) => text is [var single] && !char.IsSurrogate(single)
        ? Read(single, out value, out failure)
        : Fail(
            ConversionFailure.InvalidFormat("The text must be exactly one UTF-16 code unit that is not a surrogate."),
            out value,
            out failure);

    protected override bool TryWriteText(
        char value,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        out ConversionFailure failure
    )
    {
        failure = default;
        if (char.IsSurrogate(value))
        {
            failure = ConversionFailure.InvalidFormat("An isolated surrogate cannot be written.");

            return false;
        }

        output.Append(value);

        return true;
    }

    protected override bool IsFreeText(
        char value,
        FieldSettings settings
    ) => true;
}
