namespace Doka.Tabular;

internal sealed partial class EnumConverter
{
    /// <summary>Structural checks of <c>Build()</c>, independent of a call.</summary>
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public static IEnumerable<string> ValidateStructure(
        Type enumType,
        FieldSettings settings,
        bool isExported
    )
    {
        var shape = EnumShape.Of(enumType);
        var separator = settings.FlagsSeparator ?? ',';
        return SettingsProblems(shape, settings)
            .Concat(shape.Members.SelectMany(member => AttributeProblems(shape, member, separator)))

            // WHY: The import always accepts the C# names; a name with the separator would split into unknown names.
            .Concat(
                shape.Members.SelectMany(member => TextProblems("name", shape, member.Name, member.Name, separator)))
            .Concat(Collisions(shape, settings.AllowNumericInput, settings.Trim == true, translations: null))
            .Concat(AliasProblems(shape, settings, isExported))
            .Concat(
                settings.Trim == true
                    ? BlankAttributes(shape)
                    : []);
    }

    /// <summary>
    /// Attribute texts of white space only: a trimming field reads them as an empty value, which never names a value,
    /// so the own output would not read back.
    /// </summary>
    private static IEnumerable<string> BlankAttributes(
        EnumShape shape
    ) => shape
        .Members
        .Where(member => member.AttributeText is { Length: > 0 } text && string.IsNullOrWhiteSpace(text))
        .Select(member => $"The attribute text of {shape.Type.Name}.{member.Name} is empty after trimming.");

    /// <summary>Translations of white space only, which a trimming field reads as an empty value.</summary>
    private static IEnumerable<string> BlankTranslations(
        EnumShape shape,
        Dictionary<ulong, string> translations
    ) => translations
        .Where(entry => string.IsNullOrWhiteSpace(entry.Value))
        .Select(_ => $"The translation of a value of {shape.Type.Name} is empty after trimming.");

    private static IEnumerable<string> SettingsProblems(
        EnumShape shape,
        FieldSettings settings
    )
    {
        if (settings.FlagsSeparator is '"' or '+' or '-'
            || (settings.FlagsSeparator is { } chosen
                && (char.IsWhiteSpace(chosen)
                    || char.IsControl(chosen)
                    || char.IsSurrogate(chosen)
                    || char.IsDigit(chosen))))
        {
            yield return
                "The flags separator must not be a quote, white space, control character, surrogate, digit, plus, or minus.";
        }

        if (settings.FlagsSeparator is not null
            && !shape.IsFlags)
        {
            yield return "FlagsSeparator applies to flags enums only.";
        }

        if (settings.NumericRounding is not null)
        {
            yield return "Enums do not accept rounding.";
        }
    }

    private static IEnumerable<string> AttributeProblems(
        EnumShape shape,
        EnumMember member,
        char separator
    ) => member.AttributeText switch
    {
        { Length: 0 } => [$"The attribute text of {shape.Type.Name}.{member.Name} is empty."],
        { } text => TextProblems("attribute text", shape, member.Name, text, separator),
        null => [],
    };

    /// <summary>Flags texts must not begin or end with white space or contain the separator.</summary>
    private static IEnumerable<string> TextProblems(
        string label,
        EnumShape shape,
        string memberName,
        string text,
        char separator
    )
    {
        if (!shape.IsFlags)
        {
            yield break;
        }

        if (text.Trim(' ', '\t')
                .Length
            != text.Length)
        {
            yield return $"The {label} of {shape.Type.Name}.{memberName} begins or ends with white space.";
        }

        if (text.Contains(separator, StringComparison.Ordinal))
        {
            yield return $"The {label} of {shape.Type.Name}.{memberName} contains the flags separator.";
        }
    }

    /// <summary>Aliases with different texts need one chosen export alias; each value takes at most one.</summary>
    private static IEnumerable<string> AliasProblems(
        EnumShape shape,
        FieldSettings settings,
        bool isExported
    )
    {
        if (isExported && settings.EnumTranslationKey is null)
        {
            foreach (var group in UndecidedAliases(shape, settings))
            {
                yield return
                    $"The aliases {string.Join(", ", group.Select(member => member.Name))} of {shape.Type.Name} have different texts; choose one with ExportAlias or use TranslationKeys.";
            }
        }

        foreach (var unknown in settings.ExportAliases.Where(alias => RawOf(shape, alias) is null))
        {
            yield return $"ExportAlias names {unknown}, which is no member of {shape.Type.Name}.";
        }

        foreach (var group in settings
            .ExportAliases
            .Where(alias => RawOf(shape, alias) is not null)
            .GroupBy(alias => RawOf(shape, alias)!.Value)
            .Where(group => group.Count() > 1))
        {
            yield return
                $"ExportAlias is set more than once for the value {shape.ToNumber(group.Key)} of {shape.Type.Name}.";
        }
    }

    /// <summary>The aliases of each value whose fixed texts differ while no export alias is chosen for it.</summary>
    private static IEnumerable<IGrouping<ulong, EnumMember>> UndecidedAliases(
        EnumShape shape,
        FieldSettings settings
    ) => settings.ExportAsNumber
        ? []
        : shape
            .Members
            .GroupBy(member => member.Raw)
            .Where(group => group
                    .Select(member => member.FixedText(settings.ExportMemberName))
                    .Distinct(StringComparer.Ordinal)
                    .Skip(1)
                    .Any()
                && settings.ExportAliases.All(alias => RawOf(shape, alias) != group.Key));

    /// <summary>The raw value of the member with this C# name; <see langword="null" /> when there is none.</summary>
    private static ulong? RawOf(
        EnumShape shape,
        string memberName
    ) => shape.Members.FirstOrDefault(member => string.Equals(member.Name, memberName, StringComparison.Ordinal))
        ?.Raw;
}
