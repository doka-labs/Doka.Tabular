namespace Doka.Tabular.Excel.Tests;

/// <summary>
/// Every public workbook overload: each forwards its sheets, target, options, and cancellation token, and rejects a
/// null argument by its name.
/// </summary>
public sealed partial class ExcelWorkbookOverloadTests : IDisposable
{
    private const string SheetName = "Sheet1";

    private const string MissingCity = "tabular.conversion.missingValue row 2";

    private static readonly string?[][] s_residents = [["Ada", "Dresden"], ["Bob", "Bonn"]];

    // WHY: The map names no header texts, so the header row the options request is empty; it still shows that the
    // options reach the export.
    private static readonly string?[][] s_residentsBelowTheHeader = [[null, null], ["Ada", "Dresden"], ["Bob", "Bonn"]];

    private static readonly ExcelWorkbookExportOptions s_exportOptions = new() { WriteHeader = true };

    private static readonly ExcelWorkbookImportOptions s_importOptions = new() { Strategy = ImportStrategy.Partial };

    private readonly string _directory = Directory.CreateTempSubdirectory("tabular-workbook-")
        .FullName;

    public static TheoryData<string> ExportOverloads => [.. s_exports.Select(call => call.Name)];

    public static TheoryData<string> StreamExportOverloads =>
    [
        .. s_exports
            .Where(call => call.Target == ExportTargetKind.Stream)
            .Select(call => call.Name),
    ];

    public static TheoryData<string> ImportOverloads => [.. s_imports.Select(call => call.Name)];

    public static TheoryData<string, string> NullArguments
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var (name, parameters) in s_exports
                .Select(call => (call.Name, call.Parameters))
                .Concat(s_imports.Select(call => (call.Name, call.Parameters))))
            {
                foreach (var parameter in parameters)
                {
                    data.Add(name, parameter);
                }
            }

            return data;
        }
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void ExportAsync_PublicWorkbookOverloadsOfExportAndImport_EachHaveOneCase()
    {
        // Arrange
        var exports = s_exports
            .Select(call => call.Name)
            .Order();

        var imports = s_imports
            .Select(call => call.Name)
            .Order();

        // Act
        var exportOverloads = WorkbookOverloads(nameof(ExcelFormat.ExportAsync));
        var importOverloads = WorkbookOverloads(nameof(ExcelFormat.ImportAsync));

        // Assert
        Assert.Equal(exportOverloads, exports);
        Assert.Equal(importOverloads, imports);
    }

    [Theory]
    [MemberData(nameof(ExportOverloads))]
    public async Task ExportAsync_EveryWorkbookOverloadWithValidArguments_WritesTheResidentsToItsTarget(
        string overload
    )
    {
        // Arrange
        var call = s_exports.Single(entry => entry.Name == overload);
        var arguments = await CreateAsync(Input(["Ada", "Dresden"], ["Bob", "Bonn"]));

        // Act
        var outcome = await call.Run(arguments);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, outcome.Report.Status);
        Assert.Equal(
            call.WithOptions
                ? s_residentsBelowTheHeader
                : s_residents,
            TestFiles.Cells(
                TabularType.Excel,
                new MemoryStream(await arguments.WrittenAsync(call.Target, outcome)),
                SheetName));
    }

    [Theory]
    [MemberData(nameof(StreamExportOverloads))]
    public async Task ExportAsync_EveryWorkbookOverloadToAStream_LeavesTheStreamOpen(
        string overload
    )
    {
        // Arrange
        var call = s_exports.Single(entry => entry.Name == overload);
        var arguments = await CreateAsync(Input(["Ada", "Dresden"]));

        // Act
        await call.Run(arguments);

        // Assert
        Assert.True(arguments.Stream.CanWrite);
    }

    [Theory]
    [MemberData(nameof(ExportOverloads))]
    public async Task ExportAsync_EveryWorkbookOverloadWithACanceledToken_ReportsTheCancellation(
        string overload
    )
    {
        // Arrange
        var call = s_exports.Single(entry => entry.Name == overload);
        var arguments = await CreateAsync(Input(["Ada", "Dresden"])) with
        {
            Cancellation = new CancellationToken(canceled: true),
        };

        // Act
        var outcome = await call.Run(arguments);

        // Assert
        Assert.Equal(ReportStatus.Canceled, outcome.Report.Status);
    }

    [Theory]
    [MemberData(nameof(ImportOverloads))]
    public async Task ImportAsync_EveryWorkbookOverloadWithValidResidents_ImportsBoth(
        string overload
    )
    {
        // Arrange
        var call = s_imports.Single(entry => entry.Name == overload);
        var arguments = await CreateAsync(Input(["Ada", "Dresden"], ["Bob", "Bonn"]));

        // Act
        var outcome = await call.Run(arguments);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, outcome.Status);
        Assert.Equal(2, outcome.RowsImported);
        Assert.Equal(["Ada", "Bob"], outcome.Names);
    }

    [Theory]
    [MemberData(nameof(ImportOverloads))]
    public async Task ImportAsync_EveryWorkbookOverloadWithAResidentWithoutCity_RejectsHimAsItsStrategyRequires(
        string overload
    )
    {
        // Arrange
        var call = s_imports.Single(entry => entry.Name == overload);
        var arguments = await CreateAsync(Input(["Ada", "Dresden"], ["Bob", null]));

        // Act
        var outcome = await call.Run(arguments);

        // Assert
        Assert.Equal([MissingCity], outcome.Errors);
        Assert.Equal(
            call.WithOptions
                ? ["Ada"]
                : [],
            outcome.Names);

        Assert.Equal(
            call.WithOptions
                ? 1
                : 0,
            outcome.RowsImported);
    }

    [Theory]
    [MemberData(nameof(ImportOverloads))]
    public async Task ImportAsync_EveryWorkbookOverloadWithACanceledToken_ReportsTheCancellation(
        string overload
    )
    {
        // Arrange
        var call = s_imports.Single(entry => entry.Name == overload);
        var arguments = await CreateAsync(Input(["Ada", "Dresden"], ["Bob", "Bonn"])) with
        {
            Cancellation = new CancellationToken(canceled: true),
        };

        // Act
        var outcome = await call.Run(arguments);

        // Assert
        Assert.Equal(ReportStatus.Canceled, outcome.Status);
        Assert.Empty(outcome.Names);
    }

    [Theory]
    [MemberData(nameof(NullArguments))]
    public async Task ExportAsync_EveryWorkbookOverloadOfExportAndImportWithANullArgument_RejectsItByName(
        string overload,
        string parameter
    )
    {
        // Arrange
        var run = s_exports
            .Where(entry => entry.Name == overload)
            .Select(entry => (Func<WorkbookArguments, Task>)entry.Run)
            .Concat(
                s_imports
                    .Where(entry => entry.Name == overload)
                    .Select(entry => (Func<WorkbookArguments, Task>)entry.Run))
            .Single();

        var arguments = await CreateAsync(Input(["Ada", "Dresden"]));

        // Act
        var exception = await Record.ExceptionAsync(() => run(arguments.Without(parameter)));

        // Assert
        Assert.Equal(
            parameter,
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    private static IEnumerable<string> WorkbookOverloads(
        string method
    ) => OverloadSurface
        .Names(typeof(ExcelFormat), method)
        .Where(name => name.Contains("Workbook", StringComparison.Ordinal));

    private static byte[] Input(
        params object?[][] rows
    ) => TestFiles
        .Workbook((SheetName, rows))
        .ToArray();

    private Task<WorkbookArguments> CreateAsync(
        byte[] input
    ) => WorkbookArguments.CreateAsync(input, Path.Combine(_directory, "residents.xlsx"), Token);
}
