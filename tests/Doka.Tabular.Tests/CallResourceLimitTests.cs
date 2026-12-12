namespace Doka.Tabular.Tests;

/// <summary>
/// The spill settings of one call: a call can forbid spilling and lower the temporary-bytes limit of the format
/// instance, never allow or raise them, and a negative limit of a call is a configuration error.
/// </summary>
public sealed class CallResourceLimitTests
{
    private static readonly TabularMap<Line> s_map = TabularMap
        .For<Line>()
        .Column(x => x.Text, index: 0)
        .Build();

    public static TheoryData<bool, bool?, bool> SpillPrecedence => new()
    {
        { true, null, true },
        { true, true, true },
        { true, false, false },
        { false, null, false },
        { false, true, false },
        { false, false, false },
    };

    public static TheoryData<long?, long?, long?> TemporaryPrecedence => new()
    {
        { null, null, null },
        { null, 10, 10 },
        { 10, null, 10 },
        { 10, 5, 5 },
        { 10, 20, 10 },
        { 0, 20, 0 },
    };

    private static ResourceLimits Limits(
        bool allowSpill,
        long? maxTemporaryBytes
    ) => new(
        16,
        16,
        allowSpill,
        "tmp",
        maxTemporaryBytes,
        null,
        null,
        null);

    [Theory]
    [MemberData(nameof(SpillPrecedence))]
    public void ForCall_AllowSpillOfTheCall_CanOnlyForbidWhatTheFormatAllows(
        bool format,
        bool? call,
        bool allowed
    )
    {
        // Act
        var limits = Limits(format, null)
            .ForCall(call, null);

        // Assert
        Assert.Equal(allowed, limits.AllowSpill);
    }

    [Theory]
    [MemberData(nameof(TemporaryPrecedence))]
    public void ForCall_MaxTemporaryBytesOfTheCall_CanOnlyLowerTheFormatLimit(
        long? format,
        long? call,
        long? effective
    )
    {
        // Act
        var limits = Limits(true, format)
            .ForCall(null, call);

        // Assert
        Assert.Equal(effective, limits.MaxTemporaryBytes);
    }

    [Theory]
    [MemberData(nameof(TestFiles.Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_NegativeMaxTemporaryBytesOfTheCall_IsAConfigurationErrorBeforeReading(
        TabularType type
    )
    {
        // Act
        var report = await TestFiles.Import.ImportAsync(
            TestFiles.Create(type, ["a"]),
            type,
            s_map,
            new TabularImportOptions { MaxTemporaryBytes = -1 },
            TestFiles.Token);

        // Assert
        Assert.Equal((ReportStatus.Failed, 0L), (report.Status, report.RowsRead));

        Assert.Contains(
            report.Errors,
            error => error.Code == TabularErrorCodes.Configuration.Invalid
                && error.Message.Contains("MaxTemporaryBytes", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(TestFiles.Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_NegativeMaxTemporaryBytesOfTheCall_IsAConfigurationError(
        TabularType type
    )
    {
        // Act
        var (report, file) = await TestFiles.Export.ExportAsync(
            [new Line("a")],
            s_map,
            type,
            new TabularExportOptions { MaxTemporaryBytes = -1 },
            TestFiles.Token);

        // Assert
        Assert.Null(file);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, report.FatalError?.Code);
    }

    [Theory]
    [InlineData(TabularType.Csv, false, null, false)]
    [InlineData(TabularType.Csv, null, false, false)]
    [InlineData(TabularType.Csv, true, false, false)]
    [InlineData(TabularType.Csv, false, true, true)]
    [InlineData(TabularType.Excel, false, null, false)]
    [InlineData(TabularType.Excel, true, false, false)]
    [InlineData(TabularType.Excel, false, true, true)]
    public async Task ExportAsync_AllowSpillSetCommonOrPerFormat_InnerValueWins(
        TabularType type,
        bool? common,
        bool? inner,
        bool spills
    )
    {
        // Arrange
        var csv = new CsvFormat(new CsvFormatOptions { OutputBufferBytes = 64 });
        var excel = new ExcelFormat(new ExcelFormatOptions { OutputBufferBytes = 64 });
        var export = new TabularExport(csv, excel);
        var lines = Enumerable
            .Range(0, 200)
            .Select(number => new Line($"line {number}"))
            .ToArray();

        // Act
        var (report, file) = await export.ExportAsync(
            lines,
            s_map,
            type,
            new TabularExportOptions
            {
                AllowSpill = common,
                Csv = new CsvExportOptions { AllowSpill = inner },
                Excel = new ExcelExportOptions { AllowSpill = inner },
            },
            TestFiles.Token);

        await using var owned = file;

        // Assert
        Assert.Equal(
            spills
                ? null
                : TabularErrorCodes.Resource.LimitExceeded,
            report.FatalError?.Code);
    }

    private sealed record Line(string Text);
}
