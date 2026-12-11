using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// The column settings of nullable value types: each setting of a nullable field reaches the conversion like the
/// setting of its non-nullable field, with every argument.
/// </summary>
public sealed partial class NullableSettingTests
{
    private static readonly TimeZoneInfo s_berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    private static TabularMap<Value<T>> Map<T>(
        Action<TabularColumnBuilder<T>>? configure = null
    ) => TabularMap
        .For<Value<T>>()
        .Column(x => x.Key, index: 0)
        .Column(x => x.Item, index: 1, configure: configure)
        .Build();

    private static async Task<ImportReport<Value<T>>> ReadAsync<T>(
        string text,
        TabularMap<Value<T>> map
    ) => await CsvInstance.ImportAsync(CsvText([1, text]), map, Token);

    private static async Task<ImportReport<Value<T>>> ReadExcelAsync<T>(
        Stream file,
        TabularMap<Value<T>> map
    ) => await ExcelInstance.Format.ImportAsync(file, map, Token);

    /// <summary>Exports one value to CSV and returns the written text of the value.</summary>
    private static async Task<string?> ExportTextAsync<T>(
        T value,
        TabularMap<Value<T>> map
    )
    {
        var (report, file) = await CsvInstance.ExportAsync([new Value<T>(1, value)], map, Token);
        Assert.True(
            report.Status == ReportStatus.Succeeded,
            string.Join(" | ", report.Errors.Select(error => error.Code.Value)));

        return Cells(TabularType.Csv, file!)[0][1];
    }

    /// <summary>The value of the single record of a successful read.</summary>
    private static T ValueOf<T>(
        ImportReport<Value<T>> report
    )
    {
        Assert.True(
            report.Status == ReportStatus.Succeeded,
            string.Join(" | ", report.Errors.Select(error => error.Code.Value)));

        return Assert.Single(report.Items!)
            .Item;
    }

    /// <summary>The code of the single error of a read.</summary>
    private static TabularErrorCode ErrorOf<T>(
        ImportReport<Value<T>> report
    ) => (report.FatalError ?? Assert.Single(report.Errors)).Code;

    /// <summary>A workbook with the key and one number in a cell without a date format.</summary>
    private static MemoryStream PlainNumber(
        double value
    ) => Workbook(("Sheet1", [[1, value]]));

    /// <summary>A workbook with the key and one number in a cell with the built-in date format.</summary>
    private static MemoryStream DateNumber(
        double value
    ) => Workbook(false, new HashSet<int> { 1 }, ("Sheet1", [[1, value]]));

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Value<T>(
        int Key,
        T Item
    );
}
