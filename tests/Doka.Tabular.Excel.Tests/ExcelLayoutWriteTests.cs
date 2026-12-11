using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Excel.Tests;

/// <summary>
/// The written form of layout choices that turn features off: frozen columns without a frozen header, and a table
/// without filter, style, or banded rows.
/// </summary>
public sealed class ExcelLayoutWriteTests
{
    private static readonly TabularMap<Customer> s_customers = TabularMap
        .For<Customer>()
        .Column(x => x.Id, index: 0, configure: c => c.Header("Id"))
        .Column(x => x.Name, index: 1, configure: c => c.Header("Name"))
        .Build();

    private static readonly Customer[] s_rows = [new(1, "Ada"), new(2, "Bob")];

    [Fact]
    public async Task ExportAsync_FrozenColumnsWithoutFrozenHeader_FreezeOnlyTheColumns()
    {
        // Act
        var (report, file) = await ExcelInstance.ExportAsync(
            s_rows,
            s_customers,
            new ExcelExportOptions
            {
                WriteHeader = true,
                Layout = new ExcelLayoutOptions
                {
                    FreezeHeader = ExcelHeaderFeature.Disabled,
                    FrozenColumns = 1,
                },
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        using var document = OpenWorkbook(file!);
        var pane = document.WorkbookPart!.WorksheetParts.Single()
            .Worksheet!
            .Descendants<Pane>()
            .Single();

        Assert.Equal(
            (1d, null, "B1", PaneValues.TopRight, PaneStateValues.Frozen),
            (pane.HorizontalSplit?.Value, pane.VerticalSplit?.Value, pane.TopLeftCell?.Value, pane.ActivePane?.Value,
                pane.State?.Value));
    }

    [Fact]
    public async Task ExportAsync_HeaderWithoutFrozenHeaderOrColumns_WritesNoPane()
    {
        // Act
        var (report, file) = await ExcelInstance.ExportAsync(
            s_rows,
            s_customers,
            new ExcelExportOptions
            {
                WriteHeader = true,
                Layout = new ExcelLayoutOptions { FreezeHeader = ExcelHeaderFeature.Disabled },
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        using var document = OpenWorkbook(file!);
        Assert.Empty(
            document.WorkbookPart!.WorksheetParts.Single()
                .Worksheet!.Descendants<Pane>());
    }

    [Fact]
    public async Task ExportAsync_TableWithoutFilterStyleOrBandedRows_WritesThePlainTable()
    {
        // Act
        var (report, file) = await ExcelInstance.ExportAsync(
            s_rows,
            s_customers,
            new ExcelExportOptions
            {
                WriteHeader = true,
                Layout = new ExcelLayoutOptions
                {
                    Mode = ExcelLayoutMode.Table,
                    Filter = ExcelHeaderFeature.Disabled,
                    TableStyle = ExcelTableStyle.None,
                    BandedRows = false,
                },
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        using var document = OpenWorkbook(file!);
        var table = Table(document);
        Assert.Equal(
            ("A1:B3", null, null, false),
            (table.Reference?.Value, table.AutoFilter, table.TableStyleInfo?.Name?.Value,
                table.TableStyleInfo?.ShowRowStripes?.Value));
    }

    private static Table Table(
        SpreadsheetDocument document
    ) => document.WorkbookPart!
        .WorksheetParts
        .Single()
        .TableDefinitionParts
        .Single()
        .Table!;

    private sealed record Customer(
        int Id,
        string Name
    );
}
