using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// How an import treats the decisions of its destination: errors of the journal gate are reported while the import
/// goes on, a canceled gate stops before reading, a gate stop of a duplicate file reports the duplicate only when no
/// other error explains the stop, a strict import without valid rows writes nothing, and a destination of another
/// map or a hashed input over the limit stops before writing.
/// </summary>
public sealed class ImportDestinationTests
{
    private static readonly TabularMap<Line> s_map = TabularMap
        .For<Line>()
        .Column(x => x.Text, index: 0)
        .Build();

    [Fact]
    public async Task ImportAsync_GateWithErrorsThatProceeds_ReportsTheErrorsAndImportsTheRows()
    {
        // Arrange
        var destination = new RecordingDestination
        {
            Gate = () =>
            {
                var gate = new SinkPreparation();
                gate.Errors.Add(TabularError.Configuration("The journal reported a problem."));

                return gate;
            },
        };

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("a\nb"), s_map, destination, Partial(), Token);

        // Assert
        Assert.Equal(
            "The journal reported a problem.",
            Assert.Single(report.Errors)
                .Message);

        Assert.Equal([new Line("a"), new Line("b")], destination.Written);
        Assert.Equal(2, report.RowsRead);
    }

    [Fact]
    public async Task ImportAsync_GateThatProceedsWithoutErrors_ImportsTheRowsWithoutErrors()
    {
        // Arrange
        var destination = new RecordingDestination();

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("a\nb"), s_map, destination, Partial(), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Empty(report.Errors);
        Assert.Equal([new Line("a"), new Line("b")], destination.Written);
    }

    [Fact]
    public async Task ImportAsync_CanceledGate_IsACanceledReportWithoutReading()
    {
        // Arrange
        var destination = new RecordingDestination { Gate = () => new SinkPreparation { Canceled = true } };

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("a\nb"), s_map, destination, Partial(), Token);

        // Assert
        Assert.Equal((ReportStatus.Canceled, 0L), (report.Status, report.RowsRead));
        Assert.Equal(0, destination.Writes);
    }

    [Fact]
    public async Task ImportAsync_GateStopOfADuplicateFile_IsAValidationErrorOfTheFile()
    {
        // Arrange
        var destination = new RecordingDestination
        {
            Gate = () => new SinkPreparation
            {
                Gate = ImportGate.RejectDuplicate,
                Journal = new ImportJournalResult(Guid.NewGuid(), ImportJournalDecision.RejectedDuplicate, null),
            },
        };

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("a\nb"), s_map, destination, Partial(), Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Validation.Failed, error.Code);
        Assert.Contains("already imported", error.Message, StringComparison.Ordinal);
        Assert.Equal((0L, 0), (report.RowsRead, destination.Writes));
    }

    [Fact]
    public async Task ImportAsync_GateStopOfADuplicateFileWithAGateError_ReportsOnlyTheGateError()
    {
        // Arrange
        var destination = new RecordingDestination
        {
            Gate = () =>
            {
                var gate = new SinkPreparation
                {
                    Gate = ImportGate.RejectDuplicate,
                    Journal = new ImportJournalResult(Guid.NewGuid(), ImportJournalDecision.RejectedDuplicate, null),
                };

                gate.Errors.Add(TabularError.Configuration("The journal reported a problem."));

                return gate;
            },
        };

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("a\nb"), s_map, destination, Partial(), Token);

        // Assert
        Assert.Equal(
            "The journal reported a problem.",
            Assert.Single(report.Errors)
                .Message);

        Assert.Equal(0, destination.Writes);
    }

    [Fact]
    public async Task ImportAsync_GateStopOfASkippedFile_ReportsNoDuplicate()
    {
        // Arrange
        var destination = new RecordingDestination
        {
            Gate = () => new SinkPreparation
            {
                Gate = ImportGate.Skip,
                Journal = new ImportJournalResult(Guid.NewGuid(), ImportJournalDecision.Skipped, null),
            },
        };

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("a\nb"), s_map, destination, Partial(), Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal((0L, 0), (report.RowsRead, destination.Writes));
    }

    [Fact]
    public async Task ImportAsync_StrictImportWithoutValidRows_DoesNotWrite()
    {
        // Arrange
        var destination = new RecordingDestination();

        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8(""),
            s_map,
            destination,
            new CsvImportOptions { Strategy = ImportStrategy.Strict },
            Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 0L), (report.Status, report.RowsRead));
        Assert.Equal(0, destination.Writes);
    }

    [Fact]
    public async Task ImportAsync_PartialImportWithoutValidRows_WritesAnEmptyBatch()
    {
        // Arrange
        var destination = new RecordingDestination();

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8(""), s_map, destination, Partial(), Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 0L), (report.Status, report.RowsRead));
        Assert.Equal(1, destination.Writes);
        Assert.Empty(destination.Written);
    }

    [Fact]
    public async Task ImportAsync_GateStopOfADuplicateWithoutJournal_ReportsNoDuplicate()
    {
        // Arrange
        var destination = new RecordingDestination
        {
            Gate = () => new SinkPreparation { Gate = ImportGate.RejectDuplicate },
        };

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("a\nb"), s_map, destination, Partial(), Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal((0L, 0), (report.RowsRead, destination.Writes));
    }

    [Fact]
    public async Task ImportAsync_StrictImportWithARejectedRow_DoesNotWrite()
    {
        // Arrange
        var destination = new RecordingDestination();
        var map = TabularMap
            .For<Line>()
            .Column(x => x.Text, index: 0, configure: c => c.Validate(text => text != "bad"))
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("a\nbad"),
            map,
            destination,
            new CsvImportOptions { Strategy = ImportStrategy.Strict },
            Token);

        // Assert
        Assert.Equal((ReportStatus.Failed, 2L), (report.Status, report.RowsRead));
        Assert.Equal(0, destination.Writes);
    }

    [Fact]
    public async Task ImportAsync_HashedInputOverTheInputLimit_IsALimitErrorWithoutWriting()
    {
        // Arrange
        var directory = Directory.CreateTempSubdirectory("tabular-tests-")
            .FullName;

        var destination = new RecordingDestination();
        var format = new CsvFormat(
            new CsvFormatOptions
            {
                MaxInputBytes = 3,
                ImportBufferBytes = 0,
                TemporaryDirectory = directory,
            });

        try
        {
            // Act
            var report = await format.ImportAsync(TestInput.Utf8("a\nb\nc"), s_map, destination, Partial(), Token);

            // Assert
            Assert.Equal(
                (ReportStatus.Failed, TabularErrorCodes.Resource.LimitExceeded),
                (report.Status, report.FatalError?.Code));

            Assert.Equal(0, destination.Writes);
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ImportAsync_DestinationPreparedForAnotherMap_IsAConfigurationErrorBeforeReading()
    {
        // Arrange
        var destination = new RecordingDestination { MapProblemText = "The destination was prepared for another map." };

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("a\nb"), s_map, destination, Partial(), Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(
            "The destination was prepared for another map.",
            Assert.Single(report.Errors)
                .Message);

        Assert.Equal((0L, 0), (report.RowsRead, destination.Writes));
    }

    private static CsvImportOptions Partial() => new() { Strategy = ImportStrategy.Partial };

    private sealed record Line(string Text);

    /// <summary>
    /// A destination with a journal whose gate decision the test chooses; it records the rows of every write and
    /// returns them as imported.
    /// </summary>
    private sealed class RecordingDestination : TabularImportDestination<Line>
    {
        public Func<SinkPreparation> Gate { get; init; } = () => new SinkPreparation();

        public string? MapProblemText { get; init; }

        public int Writes { get; private set; }

        public List<Line> Written { get; } = [];

        internal override TabularError? MapProblem(
            object map
        ) => MapProblemText is null
            ? null
            : TabularError.Configuration(MapProblemText);

        internal override IImportSink<Line> CreateSink(
            ImportCall call
        ) => new Sink(this);

        private sealed class Sink : IImportSink<Line>
        {
            private readonly RecordingDestination _owner;

            public Sink(
                RecordingDestination owner
            )
            {
                _owner = owner;
            }

            public bool RequiresInputHash => true;

            public object TransactionGroup { get; } = new();

            public bool TransactionPerSheet => false;

            public Task<SinkPreparation> PrepareAsync(
                ImportSinkStart start,
                CancellationToken cancellationToken
            ) => Task.FromResult(new SinkPreparation());

            public Task<SinkPreparation> StartJournalAsync(
                CancellationToken cancellationToken
            ) => Task.FromResult(new SinkPreparation());

            public Task<SinkPreparation> GateAsync(
                Sha256Hash hash,
                long byteSize,
                CancellationToken cancellationToken
            ) => Task.FromResult(_owner.Gate());

            public async Task<SinkOutcome<Line>> WriteAsync(
                IImportRowFeed<Line> rows,
                ImportSinkWrite write,
                CancellationToken cancellationToken
            )
            {
                _owner.Writes++;
                List<Line> items = [];
                while (await rows.MoveNextAsync())
                {
                    items.Add(rows.Current.Item);
                }

                _owner.Written.AddRange(items);

                return new SinkOutcome<Line>
                {
                    RowsImported = items.Count,
                    Items = items,
                    CommitConfirmed = true,
                };
            }

            public Task<SinkOutcome<Line>> AbandonAsync() => Task.FromResult(new SinkOutcome<Line>());

            public Task ReleaseAsync() => Task.CompletedTask;

            public Task<IReadOnlyList<TabularError>> FinishAsync(
                ImportReportData report
            ) => Task.FromResult<IReadOnlyList<TabularError>>([]);

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
