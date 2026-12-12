namespace Doka.Tabular.Excel.Tests;

/// <summary>
/// The spill settings of one call for a forward-only workbook, which every Excel import buffers: a call can forbid
/// spilling and lower the temporary-bytes limit of the format instance, for one sheet and for a workbook, and a
/// spilled workbook reads the same items as one in memory.
/// </summary>
public sealed class ExcelSpillPerCallTests : IDisposable
{
    private static readonly TabularMap<Counted> s_map = TabularMap
        .For<Counted>()
        .Column(x => x.Number, index: 0)
        .Build();

    private readonly string _directory = Directory.CreateTempSubdirectory("tabular-tests-")
        .FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private ExcelFormat Format(
        long? maxTemporaryBytes = null
    ) => new(
        new ExcelFormatOptions
        {
            ImportBufferBytes = 0,
            MaxTemporaryBytes = maxTemporaryBytes,
            TemporaryDirectory = _directory,
        });

    private static async Task<byte[]> WorkbookAsync()
    {
        using var file = new MemoryStream();
        await new ExcelFormat(new ExcelFormatOptions()).ExportAsync(
            Enumerable
                .Range(1, 300)
                .Select(number => new Counted(number)),
            s_map,
            file,
            Token);

        return file.ToArray();
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(false, null, false)]
    [InlineData(null, 10L, false)]
    public async Task ImportAsync_SpillSettingsOfTheCall_LimitTheBufferOfAForwardOnlyWorkbook(
        bool? allowSpill,
        long? maxTemporaryBytes,
        bool succeeds
    )
    {
        // Arrange
        var file = await WorkbookAsync();

        // Act
        var report = await Format()
            .ImportAsync(
                new ForwardOnlyStream(new MemoryStream(file)),
                s_map,
                new ExcelImportOptions
                {
                    AllowSpill = allowSpill,
                    MaxTemporaryBytes = maxTemporaryBytes,
                },
                Token);

        // Assert
        Assert.Equal(
            succeeds
                ? null
                : TabularErrorCodes.Resource.LimitExceeded,
            report.FatalError?.Code);

        Assert.Equal(
            succeeds
                ? Enumerable
                    .Range(1, 300)
                    .Select(number => new Counted(number))
                : [],
            report.Items!);

        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task ImportAsync_MaxTemporaryBytesOfTheCallAboveTheFormatLimit_KeepsTheFormatLimit()
    {
        // Arrange
        var file = await WorkbookAsync();

        // Act
        var report = await Format(maxTemporaryBytes: 10)
            .ImportAsync(
                new ForwardOnlyStream(new MemoryStream(file)),
                s_map,
                new ExcelImportOptions { MaxTemporaryBytes = file.Length * 2L },
                Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Resource.LimitExceeded, report.FatalError?.Code);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(false, null, false)]
    [InlineData(null, false, false)]
    [InlineData(true, false, true)]
    public async Task ImportAsync_WorkbookAllowSpillOfTheCallOrTheDefaults_CallValueWins(
        bool? call,
        bool? defaults,
        bool succeeds
    )
    {
        // Arrange
        var file = await WorkbookAsync();
        var format = new ExcelFormat(
            new ExcelFormatOptions
            {
                ImportBufferBytes = 0,
                TemporaryDirectory = _directory,
                Import = new ExcelImportOptions { AllowSpill = defaults },
            });

        var definition = ExcelImport.Create();
        var sheet = definition.Add(TabularSheetName.Create("Export"), s_map);

        // Act
        var report = await format.ImportAsync(
            new ForwardOnlyStream(new MemoryStream(file)),
            definition.Build(),
            new ExcelWorkbookImportOptions { AllowSpill = call },
            Token);

        // Assert
        Assert.Equal(
            succeeds
                ? null
                : TabularErrorCodes.Resource.LimitExceeded,
            report.FatalError?.Code);

        Assert.Equal(
            succeeds
                ? 300
                : 0,
            report.Get(sheet)
                .Items?.Count
            ?? 0);
    }

    private sealed record Counted(int Number);
}
