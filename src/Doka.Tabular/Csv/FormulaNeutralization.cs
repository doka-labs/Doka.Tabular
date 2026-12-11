using System.Buffers;

namespace Doka.Tabular.Csv;

/// <summary>
/// The single-quote prefix against formula injection in CSV fields (D-030): the export puts one quote before free
/// text that a spreadsheet could take as a formula, and the import removes exactly that quote again.
/// </summary>
internal static class FormulaNeutralization
{
    /// <summary>The prefix character.</summary>
    public const char Prefix = '\'';

    // WHY: The OWASP list of formula starts, including the full-width forms some locales accept (D-030).
    private static readonly SearchValues<char> s_triggers = SearchValues.Create(
        '=',
        '+',
        '-',
        '@',
        '\t',
        '\r',
        '\n',
        '\uFF1D',
        '\uFF0B',
        '\uFF0D',
        '\uFF20');

    /// <summary>
    /// Gets whether the export puts a prefix before <paramref name="text" />: the text starts with a formula start,
    /// possibly behind quotes that are themselves part of the text.
    /// </summary>
    public static bool NeedsPrefix(
        ReadOnlySpan<char> text
    )
    {
        // WHY: Text that already starts with quotes before a formula start gets one more quote; otherwise the import
        // would remove a quote that belongs to the value, and the round trip would not be exact.
        var rest = text.TrimStart(Prefix);

        return !rest.IsEmpty && s_triggers.Contains(rest[0]);
    }

    /// <summary>
    /// Gets whether <paramref name="text" /> starts with a prefix the export wrote: a quote before text that needs
    /// one.
    /// </summary>
    public static bool HasPrefix(
        ReadOnlySpan<char> text
    ) => text is [Prefix, .. var rest] && NeedsPrefix(rest);
}
