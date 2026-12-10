using System.Collections.Frozen;
using System.Collections.Immutable;

namespace Doka.Tabular;

/// <summary>Call-specific settings that conversion needs in addition to the field settings.</summary>
internal sealed class ConversionContext
{
    private readonly Dictionary<CultureInfo, CultureInfo> _fieldCultures = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<(NumberFormatInfo, NumberTextStyle), NumberSymbols> _symbols = [];
    private readonly Dictionary<string, TimeZoneInfo?> _timeZones = new(StringComparer.Ordinal);

    public ConversionContext(
        TabularFormatKind format,
        CultureInfo callCulture,
        bool trimFields,
        IReadOnlyDictionary<string, string>? translations,
        MissingTranslationBehavior missingTranslation
    )
    {
        Format = format;

        // WHY: Translations and cultures belong to the application and may change between calls; a call keeps the
        // values of its start, the next call sees the current ones.
        CallCulture = callCulture.IsReadOnly
            ? callCulture
            : CultureInfo.ReadOnly(callCulture);

        TrimFields = trimFields;
        Translations = Snapshot(translations);
        MissingTranslation = missingTranslation;
    }

    /// <summary>
    /// Gets a buffer for intermediate text that a converter turns into its result before it returns. A context
    /// serves one call on one thread, so the buffer is never shared; its content is undefined between conversions.
    /// </summary>
    public TextBuffer Scratch { get; } = new(64);

    public TabularFormatKind Format { get; }

    private CultureInfo CallCulture { get; }

    private bool TrimFields { get; }

    public IReadOnlyDictionary<string, string>? Translations { get; }

    public MissingTranslationBehavior MissingTranslation { get; }

    /// <summary>Gets or sets whether the source workbook uses the 1904 date system.</summary>
    public bool Uses1904DateSystem { get; set; }

    /// <summary>
    /// The translations of one call: immutable dictionaries as they are, a <see cref="Dictionary{TKey,TValue}" /> with
    /// its comparer, any other dictionary with ordinal keys.
    /// </summary>
    private static IReadOnlyDictionary<string, string>? Snapshot(
        IReadOnlyDictionary<string, string>? translations
    ) => translations switch
    {
        null or FrozenDictionary<string, string> or ImmutableDictionary<string, string> => translations,
        Dictionary<string, string> dictionary => dictionary.ToFrozenDictionary(dictionary.Comparer),
        _ => translations.ToFrozenDictionary(StringComparer.Ordinal),
    };

    /// <summary>The culture of a field: its own, as frozen for this call, otherwise the culture of the call.</summary>
    public CultureInfo CultureFor(
        FieldSettings settings
    ) => settings.Culture is { } culture
        ? Frozen(culture)
        : CallCulture;

    /// <summary>Freezes the cultures of a field and of its conversion base type when the call prepares it.</summary>
    public void FreezeCultures(
        FieldSettings settings
    )
    {
        if (settings.Culture is { } culture)
        {
            Frozen(culture);
        }

        if (settings.Conversion?.BaseSettings is { } baseSettings)
        {
            FreezeCultures(baseSettings);
        }
    }

    /// <summary>
    /// The read-only copy of a field culture for this call; like the call culture, it keeps the values of the start.
    /// </summary>
    private CultureInfo Frozen(
        CultureInfo culture
    )
    {
        if (!_fieldCultures.TryGetValue(culture, out var frozen))
        {
            frozen = culture.IsReadOnly
                ? culture
                : CultureInfo.ReadOnly(culture);

            _fieldCultures.Add(culture, frozen);
        }

        return frozen;
    }

    public bool TrimFor(
        FieldSettings settings
    ) => settings.Trim ?? TrimFields;

    /// <summary>
    /// Resolves an IANA or a Windows time zone ID as the system does, once per ID text and call; an unknown ID is
    /// remembered as well.
    /// </summary>
    /// <remarks>
    /// WHY: The lookup by span finds a repeated ID without creating its string, and a remembered miss spares the system
    /// search; <see cref="TimeZoneInfo.TryFindSystemTimeZoneById" /> also avoids an exception per unknown row.
    /// </remarks>
    public bool TryFindTimeZone(
        ReadOnlySpan<char> id,
        [NotNullWhen(true)] out TimeZoneInfo? zone
    )
    {
        var lookup = _timeZones.GetAlternateLookup<ReadOnlySpan<char>>();
        if (!lookup.TryGetValue(id, out zone))
        {
            var text = id.ToString();
            if (!TimeZoneInfo.TryFindSystemTimeZoneById(text, out zone))
            {
                zone = null;
            }

            _timeZones.Add(text, zone);
        }

        return zone is not null;
    }

    /// <summary>
    /// The separators of a culture for one style, read once per call.
    /// </summary>
    /// <remarks>
    /// WHY: <see cref="NumberFormatInfo.NumberGroupSizes" /> returns a new copy on every read; a call reads them once
    /// per culture and style instead of once per cell.
    /// </remarks>
    public NumberSymbols SymbolsFor(
        NumberFormatInfo format,
        NumberTextStyle style
    )
    {
        if (!_symbols.TryGetValue((format, style), out var symbols))
        {
            symbols = NumberSymbols.Of(format, style);
            _symbols[(format, style)] = symbols;
        }

        return symbols;
    }
}
