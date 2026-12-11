using System.IO.Compression;
using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Excel.Tests;

/// <summary>
/// UTF-16 surrogates in written texts: a valid pair stays a pair also after an escape, a lone half is escaped and
/// reads back.
/// </summary>
public sealed class ExcelSurrogateTests
{
    [Fact]
    public async Task ExportAsync_TableColumnNameWithAnEscapeBeforeASurrogatePair_KeepsThePair()
    {
        // Arrange
        // WHY: The escape starts the rewritten name; the pair after it must be copied as two halves, not escaped.
        var header = $"A{(char)0x09}😀";

        // Act
        var (report, file) = await ExcelInstance.ExportAsync(
            [new Customer(1, "Ada")],
            Customers(header),
            new ExcelExportOptions
            {
                WriteHeader = true,
                Layout = new ExcelLayoutOptions { Mode = ExcelLayoutMode.Table },
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Contains("name=\"A_x0009_😀\"", Entry(file!, "xl/tables/"), StringComparison.Ordinal);
        Assert.Equal(header, Cells(TabularType.Excel, file!)[0][1]);
    }

    [Fact]
    public async Task ExportAsync_LoneLowSurrogate_IsEscapedAndReadsBack()
    {
        // Arrange
        var text = $"a{(char)0xDC00}b";

        // Act
        // WHY: The written form and its reimport are the checked contract, so both form one action.
        var (_, file) = await ExcelInstance.ExportAsync([new Customer(1, text)], Customers("Name"), Token);
        var report = await ExcelInstance.ImportAsync(file!, Customers("Name"), Token);

        // Assert
        Assert.Contains("a_xDC00_b", Entry(file!, "xl/worksheets/"), StringComparison.Ordinal);
        Assert.Equal(
            text,
            Assert.Single(report.Items!)
                .Name);
    }

    private static TabularMap<Customer> Customers(
        string header
    ) => TabularMap
        .For<Customer>()
        .Column(x => x.Id, index: 0, configure: c => c.Header("Id"))
        .Column(x => x.Name, index: 1, configure: c => c.Header(header))
        .Build();

    private static string Entry(
        Stream file,
        string prefix
    )
    {
        file.Position = 0;
        using var archive = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
        var entry = archive.Entries.First(item => item.FullName.StartsWith(prefix, StringComparison.Ordinal));
        using var reader = new StreamReader(entry.Open());

        return reader.ReadToEnd();
    }

    private sealed record Customer(
        int Id,
        string Name
    );
}
