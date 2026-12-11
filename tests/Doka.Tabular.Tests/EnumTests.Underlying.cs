using System.Text.Json.Serialization;
using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>Underlying types, native cells, invalid attribute texts and translations, and texts of flags values.</summary>
public sealed partial class EnumTests
{
    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public enum ByteLevel : byte
    {
        High = 200,
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public enum EmptyText
    {
        [JsonStringEnumMemberName("")]
        Blank = 1,
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public enum LongLevel : long
    {
        Low = -5000000000,
    }

    [Flags]
    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public enum PaddedRights
    {
        [JsonStringEnumMemberName(" read")]
        Read = 1,
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public enum SByteLevel : sbyte
    {
        Low = -100,
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public enum UIntLevel : uint
    {
        High = 4000000000,
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public enum ULongLevel : ulong
    {
        High = 10000000000000000000,
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public enum UShortLevel : ushort
    {
        High = 60000,
    }

    public static TheoryData<string> UnderlyingTypes => ["byte", "sbyte", "short", "ushort", "uint", "long", "ulong"];

    [Theory]
    [MemberData(nameof(UnderlyingTypes))]
    public async Task ExportAsync_TranslationKeysOfAnyUnderlyingType_ReceiveTheTypedValue(
        string underlying
    )
    {
        // Act
        var text = underlying switch
        {
            "byte" => await TranslatedAsync(ByteLevel.High),
            "sbyte" => await TranslatedAsync(SByteLevel.Low),
            "short" => await TranslatedAsync(Small.Minus),
            "ushort" => await TranslatedAsync(UShortLevel.High),
            "uint" => await TranslatedAsync(UIntLevel.High),
            "long" => await TranslatedAsync(LongLevel.Low),
            _ => await TranslatedAsync(ULongLevel.High),
        };

        // Assert
        Assert.Equal("translated", text);
    }

    [Theory]
    [MemberData(nameof(UnderlyingTypes))]
    public async Task ImportAsync_TranslatedTextOfAnyUnderlyingType_IsTheTypedValue(
        string underlying
    )
    {
        // Act
        var matches = underlying switch
        {
            "byte" => await ReadsTranslationAsync(ByteLevel.High),
            "sbyte" => await ReadsTranslationAsync(SByteLevel.Low),
            "short" => await ReadsTranslationAsync(Small.Minus),
            "ushort" => await ReadsTranslationAsync(UShortLevel.High),
            "uint" => await ReadsTranslationAsync(UIntLevel.High),
            "long" => await ReadsTranslationAsync(LongLevel.Low),
            _ => await ReadsTranslationAsync(ULongLevel.High),
        };

        // Assert
        Assert.True(matches);
    }

    [Fact]
    public async Task ImportAsync_NativeWholeNumberWithNumericInput_IsTheMember()
    {
        // Act
        var report = await ReadAsync(TabularType.Excel, 2d, Map<ContactStatus>(c => c.AllowNumericInput()));

        // Assert
        Assert.Equal(ContactStatus.Suspended, ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_NativeFractionWithNumericInput_IsAnInvalidFormat()
    {
        // Act
        var report = await ReadAsync(TabularType.Excel, 1.5d, Map<ContactStatus>(c => c.AllowNumericInput()));

        // Assert
        Assert.Equal(
            TabularErrorCodes.Conversion.InvalidFormat,
            Assert.Single(report.Errors)
                .Code);
    }

    [Fact]
    public async Task ImportAsync_ExcelTextCellOfAnEnum_IsReadAsText()
    {
        // Act
        var report = await ReadAsync<ContactStatus>(TabularType.Excel, "Suspended");

        // Assert
        Assert.Equal(ContactStatus.Suspended, ValueOf(report));
    }

    [Fact]
    public void Build_EmptyAttributeText_IsAConfigurationError()
    {
        // Act
        var exception = Record.Exception(() => Map<EmptyText>());

        // Assert
        Assert.Contains(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors,
            error => error.Message == "The attribute text of EmptyText.Blank is empty.");
    }

    [Fact]
    public void Build_FlagsAttributeTextWithSurroundingWhiteSpace_IsAConfigurationError()
    {
        // Act
        var exception = Record.Exception(() => Map<PaddedRights>());

        // Assert
        Assert.Contains(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors,
            error => error.Message == "The attribute text of PaddedRights.Read begins or ends with white space.");
    }

    [Fact]
    public async Task ImportAsync_EmptyTranslationOfAMember_IsAConfigurationError()
    {
        // Act
        var report = await ReadAsync(
            TabularType.Csv,
            "Active",
            Map<ContactStatus>(c => c.TranslationKeys(value => $"status.{value}")),
            new TabularImportOptions
            {
                Translations = new Dictionary<string, string>
                {
                    ["status.Inactive"] = "inaktiv",
                    ["status.Active"] = "",
                    ["status.Suspended"] = "gesperrt",
                },
            });

        // Assert
        var error = report.FatalError ?? Assert.Single(report.Errors);
        Assert.Equal(TabularErrorKind.Configuration, error.Kind);
        Assert.Contains("The translation of ContactStatus.Active is empty.", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_ZeroOfAFlagsEnumWithoutZeroMemberOrTranslations_IsAMissingTranslation(
        TabularType type
    )
    {
        // Act
        var (report, _) = await ExportTextAsync(
            type,
            (NoZero)0,
            Map<NoZero>(c => c.TranslationKeys(value => $"rights.{value}")));

        // Assert
        Assert.Equal(TabularErrorCodes.Translation.Missing, (report.FatalError ?? Assert.Single(report.Errors)).Code);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_FlagsListWithTranslationKeysAndTranslations_WritesTheTranslatedList(
        TabularType type
    )
    {
        // Act
        var (_, text) = await ExportTextAsync(
            type,
            NoZero.Read | NoZero.Write,
            Map<NoZero>(c => c.TranslationKeys(value => $"rights.{value}")),
            new TabularExportOptions
            {
                Translations = new Dictionary<string, string>
                {
                    ["rights.Read"] = "lesen",
                    ["rights.Write"] = "schreiben",
                },
            });

        // Assert
        Assert.Equal("lesen,schreiben", text);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_FlagsListWithAComponentWithoutTranslation_IsAMissingTranslation(
        TabularType type
    )
    {
        // Act
        var (report, _) = await ExportTextAsync(
            type,
            NoZero.Read | NoZero.Write,
            Map<NoZero>(c => c.TranslationKeys(value => $"rights.{value}")),
            new TabularExportOptions
            {
                Translations = new Dictionary<string, string> { ["rights.Read"] = "lesen" },
            });

        // Assert
        Assert.Equal(TabularErrorCodes.Translation.Missing, (report.FatalError ?? Assert.Single(report.Errors)).Code);
    }

    /// <summary>Exports the value with a translation key per value and returns the written text.</summary>
    private static async Task<string?> TranslatedAsync<T>(
        T value
    )
        where T : struct, Enum
    {
        var (_, text) = await ExportTextAsync(
            TabularType.Csv,
            value,
            Map<T>(c => c.TranslationKeys(member => $"level.{member}")),
            new TabularExportOptions
            {
                Translations = new Dictionary<string, string> { [$"level.{value}"] = "translated" },
            });

        return text;
    }

    /// <summary>Whether the translated text of the value reads back as the value.</summary>
    private static async Task<bool> ReadsTranslationAsync<T>(
        T value
    )
        where T : struct, Enum
    {
        var report = await ReadAsync(
            TabularType.Csv,
            "translated",
            Map<T>(c => c.TranslationKeys(member => $"level.{member}")),
            new TabularImportOptions
            {
                Translations = new Dictionary<string, string> { [$"level.{value}"] = "translated" },
            });

        return EqualityComparer<T>.Default.Equals(value, ValueOf(report));
    }
}
