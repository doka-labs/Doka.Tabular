using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Excel.Tests;

public sealed partial class ExcelConfigurationTests
{
    private static readonly Dictionary<string, (ExcelImportOptions Options, string Setting)> s_undefinedImports = new()
    {
        ["Strategy"] = (new ExcelImportOptions { Strategy = (ImportStrategy)9 }, "Strategy"),
        ["Binding"] = (new ExcelImportOptions { Binding = (ColumnBinding)9 }, "Binding"),
        ["MissingTranslation"] =
            (new ExcelImportOptions { MissingTranslation = (MissingTranslationBehavior)9 }, "MissingTranslation"),
        ["ExpectedVariant"] = (new ExcelImportOptions { ExpectedVariant = (ExcelVariant)9 }, "ExpectedVariant"),
    };

    private static readonly Dictionary<string, (ExcelWorkbookImportOptions Options, string Setting)>
        s_undefinedWorkbookImports = new()
        {
            ["Strategy"] = (new ExcelWorkbookImportOptions { Strategy = (ImportStrategy)9 }, "Strategy"),
            ["MissingTranslation"] =
                (new ExcelWorkbookImportOptions { MissingTranslation = (MissingTranslationBehavior)9 },
                    "MissingTranslation"),
            ["ExpectedVariant"] = (new ExcelWorkbookImportOptions { ExpectedVariant = (ExcelVariant)9 },
                "ExpectedVariant"),
        };

    private static readonly Dictionary<string, (ExcelLayoutOptions Layout, string Setting)> s_undefinedLayouts = new()
    {
        ["Mode"] = (new ExcelLayoutOptions { Mode = (ExcelLayoutMode)9 }, "Mode"),
        ["TableStyle"] = (new ExcelLayoutOptions
        {
            Mode = ExcelLayoutMode.Table,
            TableStyle = (ExcelTableStyle)999,
        }, "TableStyle"),
        ["Filter"] = (new ExcelLayoutOptions { Filter = (ExcelHeaderFeature)9 }, "Filter"),
        ["FreezeHeader"] = (new ExcelLayoutOptions { FreezeHeader = (ExcelHeaderFeature)9 }, "FreezeHeader"),
        ["HeaderVerticalAlignment"] =
            (new ExcelLayoutOptions { HeaderVerticalAlignment = (ExcelVerticalAlignment)9 },
                "HeaderVerticalAlignment"),
        ["HorizontalAlignment"] = (
            new ExcelLayoutOptions
            {
                Columns = new Dictionary<ColumnKey, ExcelColumnLayout>
                {
                    [ColumnKey.Create("Name")] =
                        new() { HorizontalAlignment = (ExcelHorizontalAlignment)9 },
                },
            }, "HorizontalAlignment"),
    };

    public static TheoryData<string> UndefinedImportSettings => [.. s_undefinedImports.Keys];

    public static TheoryData<string> UndefinedWorkbookImportSettings => [.. s_undefinedWorkbookImports.Keys];

    public static TheoryData<string> UndefinedLayoutSettings => [.. s_undefinedLayouts.Keys];

    [Theory]
    [MemberData(nameof(UndefinedImportSettings))]
    public async Task ImportAsync_UndefinedEnumSetting_IsAConfigurationErrorBeforeReading(
        string setting
    )
    {
        // Arrange
        var (options, name) = s_undefinedImports[setting];
        var file = Workbook(("Sheet1", [[1, "Ada"]]));

        // Act
        var report = await ExcelInstance.ImportAsync(file, s_customers, options, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid, 0L),
            (report.Status, error.Code, report.RowsRead));

        Assert.StartsWith(name + " ", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(UndefinedWorkbookImportSettings))]
    public async Task ImportAsync_UndefinedEnumSettingOfAWorkbook_IsAConfigurationErrorAndReadsNoSheet(
        string setting
    )
    {
        // Arrange
        var (options, name) = s_undefinedWorkbookImports[setting];
        var file = Workbook(("Kunden", [[1, "Ada"]]));
        var definition = ExcelImport.Create();
        var sheet = definition.Add(TabularSheetName.Create("Kunden"), s_customers);

        // Act
        var report = await ExcelInstance.Format.ImportAsync(file, definition.Build(), options, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal((ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid), (report.Status, error.Code));

        Assert.StartsWith(name + " ", error.Message, StringComparison.Ordinal);
        Assert.Empty(
            report.Get(sheet)
                .Items
            ?? []);
    }

    [Fact]
    public async Task ImportAsync_UndefinedBindingOfAWorkbookSheet_IsAConfigurationErrorOfTheSheet()
    {
        // Arrange
        var file = Workbook(("Kunden", [[1, "Ada"]]));
        var definition = ExcelImport.Create();
        definition.Add(
            TabularSheetName.Create("Kunden"),
            s_customers,
            new ExcelSheetImportOptions { Binding = (ColumnBinding)9 });

        // Act
        var report = await ExcelInstance.ImportAsync(file, definition.Build(), Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid, "Kunden"),
            (report.Status, error.Code, error.Location.SheetName?.Value));

        Assert.StartsWith("Binding ", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(UndefinedLayoutSettings))]
    public async Task ExportAsync_UndefinedEnumSettingOfTheLayout_IsAConfigurationErrorBeforeWriting(
        string setting
    )
    {
        // Arrange
        var (layout, name) = s_undefinedLayouts[setting];
        var target = new MemoryStream();

        // Act
        var report = await ExcelInstance.ExportAsync(
            s_rows,
            s_customers,
            target,
            new ExcelExportOptions
            {
                WriteHeader = true,
                Layout = layout,
            },
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid),
            (report.Status, report.FatalError?.Code));

        Assert.StartsWith(name + " ", report.FatalError?.Message, StringComparison.Ordinal);
        Assert.Equal(0, target.Length);
    }

    [Fact]
    public async Task ExportAsync_UndefinedMissingTranslation_IsAConfigurationErrorBeforeWriting()
    {
        // Arrange
        var target = new MemoryStream();

        // Act
        var report = await ExcelInstance.ExportAsync(
            s_rows,
            s_customers,
            target,
            new ExcelExportOptions { MissingTranslation = (MissingTranslationBehavior)9 },
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid),
            (report.Status, report.FatalError?.Code));

        Assert.StartsWith("MissingTranslation ", report.FatalError?.Message, StringComparison.Ordinal);
        Assert.Equal(0, target.Length);
    }

    [Fact]
    public async Task ExportAsync_UndefinedMissingTranslationOfAWorkbook_IsAConfigurationErrorBeforeWriting()
    {
        // Arrange
        var workbook = ExcelExport
            .Create()
            .Add(TabularSheetName.Create("Kunden"), new AsyncQuery<Customer>(s_rows), s_customers)
            .Build();

        var target = new MemoryStream();

        // Act
        var report = await ExcelInstance.ExportAsync(
            workbook,
            target,
            new ExcelWorkbookExportOptions { MissingTranslation = (MissingTranslationBehavior)9 },
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal((ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid), (report.Status, error.Code));

        Assert.StartsWith("MissingTranslation ", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, target.Length);
    }

    [Fact]
    public async Task ExportAsync_UndefinedEnumSettingInTheLayoutOfAWorkbookSheet_IsAConfigurationErrorOfTheSheet()
    {
        // Arrange
        var workbook = ExcelExport
            .Create()
            .Add(
                TabularSheetName.Create("Kunden"),
                new AsyncQuery<Customer>(s_rows),
                s_customers,
                new ExcelSheetExportOptions
                {
                    WriteHeader = true,
                    Layout = new ExcelLayoutOptions { HeaderVerticalAlignment = (ExcelVerticalAlignment)9 },
                })
            .Build();

        var target = new MemoryStream();

        // Act
        var report = await ExcelInstance.ExportAsync(workbook, target, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid, "Kunden"),
            (report.Status, error.Code, error.Location.SheetName?.Value));

        Assert.StartsWith("HeaderVerticalAlignment ", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, target.Length);
    }
}
