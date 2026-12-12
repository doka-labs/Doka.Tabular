namespace Doka.Tabular.Csv.Tests;

/// <summary>
/// Spilling of a forward-only CSV import that a write target reads twice, and of a buffered export, with the spill
/// settings of the call: a call that forbids spilling keeps the content in memory with the same result, a call cannot
/// allow what the format forbids, and a spilled buffer reads back the same bytes.
/// </summary>
public sealed class CsvSpillPerCallTests : IDisposable
{
    private const string Header = "Key,Value";

    private static readonly TabularMap<Row> s_map = TabularMap
        .For<Row>()
        .Column(x => x.Key, index: 0, configure: c => c.Header("Key"))
        .Column(x => x.Value, index: 1, configure: c => c.Header("Value"))
        .Build();

    private readonly string _directory = Directory.CreateTempSubdirectory("tabular-tests-")
        .FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<ImportStrategy, bool> Strategies => new()
    {
        { ImportStrategy.Strict, false },
        { ImportStrategy.Partial, true },
    };

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private CsvFormat Format(
        bool allowSpill = true
    ) => new(
        new CsvFormatOptions
        {
            ImportBufferBytes = 512,
            OutputBufferBytes = 512,
            AllowSpill = allowSpill,
            TemporaryDirectory = _directory,
        });

    /// <summary>Rows over the buffer, one with a quoted line break, and with a repeated key as the last row.</summary>
    private static string Input(
        bool repeatedKey
    )
    {
        var lines = Enumerable
            .Range(1, 200)
            .Select(number => $"k{number},{number}")
            .Prepend("\"k0\nsecond line\",0")
            .Prepend(Header);

        return string.Join(
            "\n",
            repeatedKey
                ? lines.Append("k1,99")
                : lines);
    }

    /// <summary>Imports through a batch writer that counts the own files of the call each time it receives rows.</summary>
    private async Task<(ImportReport<Row> Report, List<Row> Stored, int MostFiles)> ImportAsync(
        CsvFormat format,
        string input,
        CsvImportOptions options,
        CancellationToken cancellationToken
    )
    {
        List<Row> stored = [];
        var mostFiles = 0;
        var destination = TabularBatchDestination.For<Row>(
            (batch, _) =>
            {
                mostFiles = Math.Max(
                    mostFiles,
                    Directory.GetFiles(_directory)
                        .Length);

                stored.AddRange(batch);

                return Task.CompletedTask;
            },
            new TabularBatchOptions { BatchSize = 50 });

        var report = await format.ImportAsync(
            new ForwardOnlyStream(TestInput.Utf8(input)),
            s_map,
            destination,
            options with { Binding = ColumnBinding.ByHeaderName },
            cancellationToken);

        return (report, stored, mostFiles);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task ImportAsync_CallForbidsSpilling_ReadsTheSecondPassFromMemoryWithTheSameResult(
        ImportStrategy strategy,
        bool sourceKey
    )
    {
        // Arrange
        var input = Input(sourceKey);
        var options = new CsvImportOptions
        {
            Strategy = strategy,
            SourceKey = sourceKey
                ? s_map.Key(x => x.Key)
                : null,
        };

        // Act
        // WHY: The equal result with and without spilling is the checked contract, so both runs form one action.
        var spilled = await ImportAsync(Format(), input, options, Token);
        var inMemory = await ImportAsync(Format(), input, options with { AllowSpill = false }, Token);

        // Assert
        Assert.Equal((1, 0), (spilled.MostFiles, inMemory.MostFiles));
        Assert.Equal(
            (spilled.Report.Status, spilled.Report.RowsRead, spilled.Report.RowsImported, spilled.Report.RowsRejected),
            (inMemory.Report.Status, inMemory.Report.RowsRead, inMemory.Report.RowsImported,
                inMemory.Report.RowsRejected));

        Assert.Equal(spilled.Stored, inMemory.Stored);
        Assert.Contains(new Row("k0\nsecond line", 0), inMemory.Stored);
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task ImportAsync_CallAllowsWhatTheFormatForbids_DoesNotSpill()
    {
        // Act
        var (report, _, mostFiles) = await ImportAsync(
            Format(allowSpill: false),
            Input(false),
            new CsvImportOptions { AllowSpill = true },
            Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 0), (report.Status, mostFiles));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ImportAsync_FatalSyntaxErrorAfterAValidRow_FailsAlikeAndLeavesNoFile(
        bool allowSpill
    )
    {
        // Arrange
        var input = Input(false) + "\n\"open,1";

        // Act
        var (report, stored, _) = await ImportAsync(
            Format(),
            input,
            new CsvImportOptions { AllowSpill = allowSpill },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.NotNull(report.FatalError);
        Assert.Empty(stored);
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task ImportAsync_CanceledWhileTheSpilledSecondPassIsWritten_IsCanceledAndLeavesNoFile()
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var destination = TabularBatchDestination.For<Row>(

            // WHY: The writer runs inside the awaited import, before the source of the token is disposed.
            // ReSharper disable once AccessToDisposedClosure
            async (_, _) => await cancellation.CancelAsync(),
            new TabularBatchOptions { BatchSize = 10 });

        // Act
        var report = await Format()
            .ImportAsync(
                new ForwardOnlyStream(TestInput.Utf8(Input(false))),
                s_map,
                destination,
                new CsvImportOptions { Binding = ColumnBinding.ByHeaderName },
                cancellation.Token);

        // Assert
        Assert.Equal(ReportStatus.Canceled, report.Status);
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task ExportAsync_SpilledBufferedExport_ReadsBackTheSameBytesAsInMemory()
    {
        // Arrange
        var rows = Enumerable
            .Range(1, 2000)
            .Select(number => new Row($"k{number}", number))
            .ToArray();

        // Act
        // WHY: The equal bytes with and without spilling are the checked contract, so both exports form one action.
        var (_, spilled) = await Format()
            .ExportAsync(rows, s_map, Token);

        var (_, inMemory) =
            await new CsvFormat(new CsvFormatOptions { TemporaryDirectory = _directory }).ExportAsync(
                rows,
                s_map,
                Token);

        // Assert
        await using var spilledFile = spilled;
        await using var memoryFile = inMemory;
        Assert.Single(Directory.GetFiles(_directory));
        using var spilledCopy = new MemoryStream();
        using var memoryCopy = new MemoryStream();
        await spilled!.CopyToAsync(spilledCopy, Token);
        await inMemory!.CopyToAsync(memoryCopy, Token);
        Assert.Equal(memoryCopy.ToArray(), spilledCopy.ToArray());
    }

    [Theory]
    [InlineData(null, 100L, false)]
    [InlineData(100L, 1_000_000L, false)]
    [InlineData(1_000_000L, null, true)]
    public async Task ExportAsync_MaxTemporaryBytesOfTheCall_LowersButNeverRaisesTheFormatLimit(
        long? format,
        long? call,
        bool succeeds
    )
    {
        // Arrange
        var csv = new CsvFormat(
            new CsvFormatOptions
            {
                OutputBufferBytes = 512,
                TemporaryDirectory = _directory,
                MaxTemporaryBytes = format,
            });

        var rows = Enumerable
            .Range(1, 2000)
            .Select(number => new Row($"k{number}", number));

        // Act
        var (report, file) = await csv.ExportAsync(
            rows,
            s_map,
            new CsvExportOptions { MaxTemporaryBytes = call },
            Token);

        await using var owned = file;

        // Assert
        Assert.Equal(
            succeeds
                ? null
                : TabularErrorCodes.Resource.LimitExceeded,
            report.FatalError?.Code);
    }

    private sealed record Row(
        string Key,
        int Value
    );
}
