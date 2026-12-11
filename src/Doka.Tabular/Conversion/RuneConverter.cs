using System.Buffers;
using System.Text;

namespace Doka.Tabular;

internal sealed class RuneConverter : ValueConverter<Rune>
{
    protected override ReadStatus TryRead(
        ReadOnlySpan<char> text,
        FieldSettings settings,
        ConversionContext context,
        out Rune value,
        out ConversionFailure failure
    ) => Rune.DecodeFromUtf16(text, out var rune, out var consumed) == OperationStatus.Done && consumed == text.Length
        ? Read(rune, out value, out failure)
        : Fail(
            ConversionFailure.InvalidFormat("The text must be exactly one Unicode scalar value."),
            out value,
            out failure);

    protected override bool TryWriteText(
        Rune value,
        FieldSettings settings,
        ConversionContext context,
        TextBuffer output,
        out ConversionFailure failure
    )
    {
        failure = default;
        output.Advance(value.EncodeToUtf16(output.GetSpan(2)));

        return true;
    }

    protected override bool IsFreeText(
        Rune value,
        FieldSettings settings
    ) => true;
}
