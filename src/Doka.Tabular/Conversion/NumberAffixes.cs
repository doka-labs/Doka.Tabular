namespace Doka.Tabular;

/// <summary>
/// The texts a culture puts before and after a positive and a negative currency or percent amount, without their spaces,
/// as .NET writes them for the patterns of the culture, such as <c>($1)</c> or <c>-1 %</c>.
/// </summary>
internal sealed record NumberAffixes(
    string PositivePrefix,
    string PositiveSuffix,
    string NegativePrefix,
    string NegativeSuffix
)
{
    /// <summary>The affixes of the positive and the negative pattern of a writer of whole amounts.</summary>
    public static NumberAffixes Of(
        Func<decimal, string> write
    )
    {
        var (positivePrefix, positiveSuffix) = Split(write(1m), write(2m));
        var (negativePrefix, negativeSuffix) = Split(write(-1m), write(-2m));

        return new NumberAffixes(positivePrefix, positiveSuffix, negativePrefix, negativeSuffix);
    }

    /// <summary>
    /// Splits the amounts 1 and 2 written in one pattern into the texts they share before and after the amount.
    /// </summary>
    /// <remarks>
    /// WHY: A currency symbol may contain digits, such as <c>1$</c>; the amount is the one character in which both texts
    /// differ, so the shared prefix and suffix are exactly the affixes, whatever the symbol contains.
    /// </remarks>
    private static (string Prefix, string Suffix) Split(
        string one,
        string two
    )
    {
        var prefix = one
            .AsSpan()
            .CommonPrefixLength(two);

        var suffix = 0;
        while (suffix < one.Length - prefix
            && suffix < two.Length - prefix
            && one[^(suffix + 1)] == two[^(suffix + 1)])
        {
            suffix++;
        }

        return (WithoutSpaces(one[..prefix]), WithoutSpaces(one[^suffix..]));
    }

    private static string WithoutSpaces(
        string text
    ) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));
}
