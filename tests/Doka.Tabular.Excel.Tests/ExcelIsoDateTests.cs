using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Excel.Tests;

/// <summary>
/// Calendar and clock limits of ISO 8601 date cells (<c>t="d"</c>) and instants before the first date.
/// </summary>
public sealed class ExcelIsoDateTests
{
    private static ExcelImportOptions Partial => new() { Strategy = ImportStrategy.Partial };

    [Theory]
    [InlineData("2024-02-30")]
    [InlineData("2023-02-29")]
    [InlineData("2024-04-01T25:00")]
    [InlineData("2024-04-01T24:00:01")]
    [InlineData("2024-04-01T10:60")]
    [InlineData("2024-04-01T10:00:60")]
    [InlineData("24:00:01")]
    public async Task ImportAsync_IsoDateCellWithAnImpossibleDateOrTime_IsASyntaxError(
        string text
    )
    {
        // Arrange
        var workbook = RawWorkbook.Create($"""<row r="1"><c r="A1" t="d"><v>{text}</v></c></row>""");

        // Act
        var report = await ExcelInstance.ImportAsync(workbook, Moments(), Partial, Token);

        // Assert
        Assert.Equal(
            (TabularErrorCodes.Parsing.InvalidSyntax,
                "The worksheet contains an invalid cell: A date cell is not an ISO 8601 date, time or duration."),
            (report.FatalError?.Code, report.FatalError?.Message));

        Assert.Empty(report.Items!);
    }

    [Theory]
    [InlineData("2024-02-29", 2024, 2, 29, 0)]
    [InlineData("2024-04-01T24:00", 2024, 4, 2, 0)]
    [InlineData("2024-04-01T23:59:59", 2024, 4, 1, 86_399)]
    public async Task ImportAsync_IsoDateCellAtTheCalendarOrClockLimit_IsRead(
        string text,
        int year,
        int month,
        int day,
        int seconds
    )
    {
        // Arrange
        var workbook = RawWorkbook.Create($"""<row r="1"><c r="A1" t="d"><v>{text}</v></c></row>""");

        // Act
        var report = await ExcelInstance.ImportAsync(workbook, Moments(), Partial, Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal(
            new DateTime(year, month, day).AddSeconds(seconds),
            Assert.Single(report.Items!)
                .Value);
    }

    [Fact]
    public async Task ImportAsync_ZonedInstantBeforeTheFirstCalendarDay_IsOutOfRange()
    {
        // Arrange
        // WHY: The UTC time of this instant lies on the day before 0001-01-01, which no date can hold.
        var workbook = RawWorkbook.Create("""<row r="1"><c r="A1" t="d"><v>0001-01-01T00:30+01:00</v></c></row>""");
        var map = TabularMap
            .For<Moment>()
            .Column(x => x.Value, index: 0, configure: c => c.ExcelAsUtc())
            .Build();

        // Act
        var report = await ExcelInstance.ImportAsync(workbook, map, Partial, Token);

        // Assert
        Assert.Equal(
            (TabularErrorCodes.Conversion.OutOfRange, null),
            (Assert.Single(report.Errors)
                .Code, report.FatalError));

        Assert.Empty(report.Items!);
    }

    [Theory]
    [InlineData("1899-12-29", false)]
    [InlineData("1899-12-29T23:59:59", false)]
    [InlineData("1899-12-29T24:00", false)]
    [InlineData("1800-01-01T12:00", false)]
    [InlineData("1899-12-31", false)]
    [InlineData("1903-12-31", true)]
    [InlineData("1903-12-31T23:59:59", true)]
    [InlineData("1903-12-30T24:00", true)]
    public async Task ImportAsync_ZonelessIsoDateBeforeTheFirstDateOfTheDateSystem_IsOutOfRangeAndTheImportContinues(
        string text,
        bool date1904
    )
    {
        // Arrange
        var workbook = RawWorkbook.Create(
            $"""
            <row r="1"><c r="A1" t="d"><v>{text}</v></c></row>
            <row r="2"><c r="A2" t="d"><v>2024-04-01</v></c></row>
            """,
            workbookBeforeSheets: date1904
                ? """<workbookPr date1904="1"/>"""
                : "");

        // Act
        var report = await ExcelInstance.ImportAsync(workbook, Moments(), Partial, Token);

        // Assert
        Assert.Null(report.FatalError);
        Assert.Equal(
            (TabularErrorCodes.Conversion.OutOfRange, 1L),
            (Assert.Single(report.Errors)
                .Code, report.Errors[0].Location.RecordNumber!.Value));

        Assert.Equal(
            new DateTime(2024, 4, 1),
            Assert.Single(report.Items!)
                .Value);
    }

    [Theory]
    [InlineData("1900-01-01", false, 1900, 1, 1)]
    [InlineData("1904-01-01", true, 1904, 1, 1)]
    [InlineData("1903-12-31T24:00", true, 1904, 1, 1)]
    public async Task ImportAsync_ZonelessIsoDateOnTheFirstDateOfTheDateSystem_IsRead(
        string text,
        bool date1904,
        int year,
        int month,
        int day
    )
    {
        // Arrange
        var workbook = RawWorkbook.Create(
            $"""<row r="1"><c r="A1" t="d"><v>{text}</v></c></row>""",
            workbookBeforeSheets: date1904
                ? """<workbookPr date1904="1"/>"""
                : "");

        // Act
        var report = await ExcelInstance.ImportAsync(workbook, Moments(), Partial, Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal(
            new DateTime(year, month, day),
            Assert.Single(report.Items!)
                .Value);
    }

    private static TabularMap<Moment> Moments() => TabularMap
        .For<Moment>()
        .Column(x => x.Value, index: 0)
        .Build();

    // WHY: Only the import creates instances, through the constructor the map binds by reflection.
    // ReSharper disable once ClassNeverInstantiated.Local
    private sealed record Moment(DateTime Value);
}
