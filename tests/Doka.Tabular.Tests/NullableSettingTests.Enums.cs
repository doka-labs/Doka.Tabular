using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

public sealed partial class NullableSettingTests
{
    [Flags]
    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public enum Rights
    {
        Read = 1,
        Write = 2,
    }

    // WHY: The alias tests need two members that share one value, so the duplicate is the fixture under test.
    [SuppressMessage(
        "Design",
        "CA1069:Enums values should not be duplicated",
        Justification = "The alias case needs two members with the same value.")]
    public enum SharedValue
    {
        Active = 1,
        Enabled = 1,
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public enum Switch
    {
        [JsonStringEnumMemberName("on")]
        On = 1,
    }

    private static readonly Guid s_guid = Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff");

    [Fact]
    public async Task TranslationKeys_NullableEnum_WritesTheTranslationOfTheSelectedKey()
    {
        // Arrange
        var map = Map<Switch?>(c => c.TranslationKeys(value => $"switch.{value}"));

        // Act
        var (_, file) = await CsvInstance.ExportAsync(
            [new Value<Switch?>(1, Switch.On)],
            map,
            new CsvExportOptions { Translations = new Dictionary<string, string> { ["switch.On"] = "an" } },
            Token);

        // Assert
        Assert.Equal("an", Cells(TabularType.Csv, file!)[0][1]);
    }

    [Fact]
    public void TranslationKeys_NullSelectorOnANullableEnum_ThrowsArgumentNullException()
    {
        // Act
        var exception = Record.Exception(() => Map<Switch?>(c => c.TranslationKeys(null!)));

        // Assert
        Assert.Equal(
            "keySelector",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Fact]
    public async Task AllowNumericInput_NullableEnum_ReadsTheNumberOfAMember()
    {
        // Act
        var report = await ReadAsync("1", Map<Switch?>(c => c.AllowNumericInput()));

        // Assert
        Assert.Equal(Switch.On, ValueOf(report));
    }

    [Fact]
    public async Task AllowNumericInput_NotSetOnANullableEnum_RejectsANumber()
    {
        // Act
        var report = await ReadAsync("1", Map<Switch?>());

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
    }

    [Fact]
    public async Task ExportAsNumber_NullableEnum_WritesTheNumber()
    {
        // Act
        var text = await ExportTextAsync(Switch.On, Map<Switch?>(c => c.ExportAsNumber()));

        // Assert
        Assert.Equal("1", text);
    }

    [Fact]
    public async Task ExportAsNumber_NotSetOnANullableEnum_WritesTheAttributeText()
    {
        // Act
        var text = await ExportTextAsync(Switch.On, Map<Switch?>());

        // Assert
        Assert.Equal("on", text);
    }

    [Fact]
    public async Task ExportMemberName_NullableEnum_WritesTheMemberNameInsteadOfTheAttributeText()
    {
        // Act
        var text = await ExportTextAsync(Switch.On, Map<Switch?>(c => c.ExportMemberName()));

        // Assert
        Assert.Equal("On", text);
    }

    [Theory]
    [InlineData(nameof(SharedValue.Active))]
    [InlineData(nameof(SharedValue.Enabled))]
    public async Task ExportAlias_NullableEnum_WritesTheChosenMember(
        string member
    )
    {
        // Act
        var text = await ExportTextAsync(SharedValue.Active, Map<SharedValue?>(c => c.ExportAlias(member)));

        // Assert
        Assert.Equal(member, text);
    }

    [Fact]
    public void ExportAlias_UnknownMemberOfANullableEnum_FailsTheBuild()
    {
        // Act
        var exception = Record.Exception(() => Map<SharedValue?>(c => c.ExportAlias("Unknown")));

        // Assert
        Assert.Contains(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors,
            error => error.Message.StartsWith("ExportAlias names Unknown", StringComparison.Ordinal));
    }

    [Fact]
    public void ExportAlias_SameValueTwice_FailsTheBuild()
    {
        // Act
        var exception = Record.Exception(() => Map<SharedValue>(c => c
            .ExportAlias(nameof(SharedValue.Active))
            .ExportAlias(nameof(SharedValue.Enabled))));

        // Assert
        var error = Assert.Single(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors);

        Assert.Contains("ExportAlias is set more than once for the value 1", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FlagsSeparator_NullableFlagsEnum_ReadsTheListWithTheSeparator()
    {
        // Act
        var report = await ReadAsync("Read|Write", Map<Rights?>(c => c.FlagsSeparator('|')));

        // Assert
        Assert.Equal(Rights.Read | Rights.Write, ValueOf(report));
    }

    [Fact]
    public async Task FlagsSeparator_NullableFlagsEnum_WritesTheListWithTheSeparator()
    {
        // Act
        var text = await ExportTextAsync(Rights.Read | Rights.Write, Map<Rights?>(c => c.FlagsSeparator('|')));

        // Assert
        Assert.Equal("Read|Write", text);
    }

    [Fact]
    public void FlagsSeparator_EnumWithoutFlags_FailsTheBuild()
    {
        // Act
        var exception = Record.Exception(() => Map<Switch?>(c => c.FlagsSeparator('|')));

        // Assert
        var error = Assert.Single(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors);

        Assert.Contains("FlagsSeparator applies to flags enums only.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AcceptGuidFormats_NullableGuid_ReadsAnAcceptedFormat()
    {
        // Act
        var report = await ReadAsync("6f9619ff8b86d011b42d00c04fc964ff", Map<Guid?>(c => c.AcceptGuidFormats("N")));

        // Assert
        Assert.Equal(s_guid, ValueOf(report));
    }

    [Fact]
    public async Task AcceptGuidFormats_NullableGuid_RejectsAnotherFormat()
    {
        // Act
        var report = await ReadAsync("6f9619ff-8b86-d011-b42d-00c04fc964ff", Map<Guid?>(c => c.AcceptGuidFormats("N")));

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, ErrorOf(report));
    }

    [Fact]
    public void AcceptGuidFormats_UnknownLetter_FailsTheBuild()
    {
        // Act
        var exception = Record.Exception(() => Map<Guid?>(c => c.AcceptGuidFormats("DQ")));

        // Assert
        var error = Assert.Single(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors);

        Assert.Contains("limited to the letters D, N, B, P, and X", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GuidExportFormat_NullableGuid_WritesTheChosenFormat()
    {
        // Act
        var text = await ExportTextAsync(s_guid, Map<Guid?>(c => c.GuidExportFormat("B")));

        // Assert
        Assert.Equal("{6f9619ff-8b86-d011-b42d-00c04fc964ff}", text);
    }

    [Theory]
    [InlineData("DN")]
    [InlineData("Q")]
    public void GuidExportFormat_NotASingleKnownLetter_FailsTheBuild(
        string format
    )
    {
        // Act
        var exception = Record.Exception(() => Map<Guid?>(c => c.GuidExportFormat(format)));

        // Assert
        var error = Assert.Single(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors);

        Assert.Contains("one of the letters D, N, B, P, and X", error.Message, StringComparison.Ordinal);
    }
}
