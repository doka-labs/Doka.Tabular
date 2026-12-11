using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Excel.Tests;

/// <summary>Workbook sheets whose time column takes the time zone of each row from a zone column.</summary>
public sealed class ExcelTimeZoneColumnTests
{
    private static readonly ColumnKey s_zone = ColumnKey.Create("Zone");

    private static readonly TabularMap<Visit> s_visits = TabularMap
        .For<Visit>()
        .Column(x => x.Site, index: 0)
        .Column(x => x.Start, index: 1, configure: c => c.FileTimeZoneFrom(s_zone))
        .Column(x => x.Zone, index: 2)
        .Build();

    private static DateTime Utc(
        int hour
    ) => new(
        2024,
        7,
        1,
        hour,
        0,
        0,
        DateTimeKind.Utc);

    [Fact]
    public async Task ImportAsync_WorkbookSheetsWithZoneColumns_ResolveNativeAndTextDatesPerRow()
    {
        // Arrange
        // WHY: 45474.5 is 2024-07-01 12:00 as a native date; the second sheet has the same local time as text.
        var input = Workbook(
            false,
            new HashSet<int> { 1 },
            ("Native", [["Dresden", 45474.5, "Europe/Berlin"], ["Boston", 45474.5, "America/New_York"]]),
            ("Text", [["Lyon", "2024-07-01T12:00:00", "W. Europe Standard Time"]]));

        var definition = ExcelImport.Create();
        var native = definition.Add(TabularSheetName.Create("Native"), s_visits);
        var text = definition.Add(TabularSheetName.Create("Text"), s_visits);

        // Act
        var report = await ExcelInstance.Format.ImportAsync(input, definition.Build(), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            [new Visit("Dresden", Utc(10), "Europe/Berlin"), new Visit("Boston", Utc(16), "America/New_York")],
            report.Get(native)
                .Items);

        Assert.Equal(
            [new Visit("Lyon", Utc(10), "W. Europe Standard Time")],
            report.Get(text)
                .Items);
    }

    [Fact]
    public async Task ImportAsync_WorkbookSheetWithAnUnknownZone_RejectsTheRowOfThatSheet()
    {
        // Arrange
        var input = Workbook(
            false,
            new HashSet<int> { 1 },
            ("Native", [["Dresden", 45474.5, "Europe/Berlin"], ["Nowhere", 45474.5, "Mars/Olympus"]]));

        var definition = ExcelImport.Create();
        var native = definition.Add(TabularSheetName.Create("Native"), s_visits);

        // Act
        var report = await ExcelInstance.Format.ImportAsync(
            input,
            definition.Build(),
            new ExcelWorkbookImportOptions { Strategy = ImportStrategy.Partial },
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (TabularErrorCodes.Conversion.UnknownTimeZone, ColumnKey.Create("Start"), 2, "Native"),
            (error.Code, error.Location.ColumnKey, error.Location.RowNumber, error.Location.SheetName?.Value));

        Assert.Equal(
            [new Visit("Dresden", Utc(10), "Europe/Berlin")],
            report.Get(native)
                .Items);
    }

    [Fact]
    public async Task ExportAsync_WorkbookSheetWithZoneColumn_ReadsBackTheSameInstants()
    {
        // Arrange
        Visit[] visits = [new("Dresden", Utc(10), "Europe/Berlin"), new("Boston", Utc(16), "America/New_York")];
        var workbook = ExcelExport
            .Create()
            .Add(TabularSheetName.Create("Visits"), visits, s_visits)
            .Build();

        var definition = ExcelImport.Create();
        var sheet = definition.Add(TabularSheetName.Create("Visits"), s_visits);

        // Act
        // WHY: The round trip of the own output is the checked contract, so export and reimport form one action.
        var (_, file) = await ExcelInstance.ExportAsync(workbook, Token);
        var report = await ExcelInstance.Format.ImportAsync(file!, definition.Build(), Token);

        // Assert
        Assert.Equal(
            ["45474.5", "45474.5"],
            Cells(TabularType.Excel, file!, "Visits")
                .Select(row => row[1]));

        Assert.Equal(
            visits,
            report.Get(sheet)
                .Items);
    }

    private sealed record Visit(
        string Site,
        DateTime Start,
        string Zone
    );
}
