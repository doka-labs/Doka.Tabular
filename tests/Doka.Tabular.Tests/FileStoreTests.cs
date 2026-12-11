using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Exports into a storage adapter: a failing or canceled export log, store, or result ends the export with its error,
/// stores nothing it should not, and ends the log entry.
/// </summary>
public sealed class FileStoreTests
{
    private static readonly Row[] s_rows = [new(1)];

    private static readonly TabularMap<Row> s_map = TabularMap
        .For<Row>()
        .Column(x => x.Number, index: 0)
        .Build();

    [Fact]
    public async Task ExportAsync_RetentionWithoutExportLog_IsAConfigurationErrorAndStoresNothing()
    {
        // Arrange
        var store = new ScriptedStore();
        var target = TabularFileTarget
            .To(store, "out.csv")
            .WithRetention(TimeSpan.FromDays(1));

        // Act
        var report = await CsvInstance.ExportAsync(s_rows, s_map, target, Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, report.FatalError?.Code);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task ExportAsync_ExportLogCheckWithProblems_StopsWithTheseProblemsBeforeTheStart()
    {
        // Arrange
        var store = new ScriptedStore();
        var journal = new ScriptedJournal
        {
            Problems = [TabularError.Configuration("first problem"), TabularError.Configuration("second problem")],
        };

        // Act
        var report = await CsvInstance.ExportAsync(s_rows, s_map, Target(store, journal), Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal("first problem", report.FatalError?.Message);
        Assert.Contains(report.Errors, error => error.Message == "second problem");
        Assert.Equal((false, 0), (journal.Started, store.Saves));
    }

    [Fact]
    public async Task ExportAsync_ExportLogWithoutProblems_StoresTheFileAndMarksItReady()
    {
        // Arrange
        var store = new ScriptedStore();
        var journal = new ScriptedJournal();

        // Act
        var report = await CsvInstance.ExportAsync(s_rows, s_map, Target(store, journal), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(journal.ExportId, report.FileId);
        Assert.Equal((1, true), (store.Saves, journal.Ready));
    }

    [Fact]
    public async Task ExportAsync_ExportLogStartThrows_IsAWriteFailureAndStoresNothing()
    {
        // Arrange
        var store = new ScriptedStore();
        var journal = new ScriptedJournal { OnStart = _ => throw new InvalidOperationException("log down") };

        // Act
        var report = await CsvInstance.ExportAsync(s_rows, s_map, Target(store, journal), Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Persistence.WriteFailed, report.FatalError?.Code);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task ExportAsync_ExportLogStartCanceledByTheCall_EndsCanceledAndStoresNothing()
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var store = new ScriptedStore();
        var journal = new ScriptedJournal
        {
            OnStart = CancelAndThrow(cancellation),
        };

        // Act
        var report = await CsvInstance.ExportAsync(s_rows, s_map, Target(store, journal), cancellation.Token);

        // Assert
        Assert.Equal(ReportStatus.Canceled, report.Status);
        Assert.Null(report.FatalError);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task ExportAsync_MarkStoringCanceledByTheCall_EndsCanceledWithoutCallingTheStore()
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var store = new ScriptedStore();
        var journal = new ScriptedJournal
        {
            OnStoring = CancelAndThrow(cancellation),
        };

        // Act
        var report = await CsvInstance.ExportAsync(s_rows, s_map, Target(store, journal), cancellation.Token);

        // Assert
        Assert.Equal(ReportStatus.Canceled, report.Status);
        Assert.Equal(0, store.Saves);
        Assert.Equal(ReportStatus.Canceled, journal.Ended);
    }

    [Fact]
    public async Task ExportAsync_StoreThrows_IsAnIoFailureAndEndsTheLogWithoutAFile()
    {
        // Arrange
        var store = new ScriptedStore { OnSave = (_, _) => throw new IOException("store down") };
        var journal = new ScriptedJournal();

        // Act
        var report = await CsvInstance.ExportAsync(s_rows, s_map, Target(store, journal), Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Io.Failed, report.FatalError?.Code);
        Assert.Equal((ReportStatus.Failed, null), (journal.Ended, journal.EndedFileId));
        Assert.False(journal.Ready);
    }

    [Fact]
    public async Task ExportAsync_StoreCanceledByTheCall_EndsCanceled()
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var store = new ScriptedStore { OnSave = CancelSave(cancellation) };

        // Act
        var report = await CsvInstance.ExportAsync(
            s_rows,
            s_map,
            TabularFileTarget.To(store, "out.csv"),
            cancellation.Token);

        // Assert
        Assert.Equal(ReportStatus.Canceled, report.Status);
        Assert.Null(report.FatalError);
    }

    [Theory]
    [InlineData("exportId")]
    [InlineData("byteSize")]
    [InlineData("sha256")]
    [InlineData("null")]
    public async Task ExportAsync_StoreResultThatDoesNotMatchTheFile_IsAnInvalidResult(
        string mismatch
    )
    {
        // Arrange
        var store = new ScriptedStore
        {
            OnSave = (request, _) => mismatch switch
            {
                "exportId" => new TabularStoredFile(Guid.NewGuid(), Guid.NewGuid(), request.ByteSize, request.Sha256),
                "byteSize" => new TabularStoredFile(
                    request.ExportId,
                    Guid.NewGuid(),
                    request.ByteSize + 1,
                    request.Sha256),
                "sha256" => new TabularStoredFile(
                    request.ExportId,
                    Guid.NewGuid(),
                    request.ByteSize,
                    Sha256Hash.Parse(new string('0', 64))),
                _ => null,
            },
        };

        var journal = new ScriptedJournal();

        // Act
        var report = await CsvInstance.ExportAsync(s_rows, s_map, Target(store, journal), Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Callback.InvalidResult, report.FatalError?.Code);
        Assert.Equal(ReportStatus.Failed, journal.Ended);
        Assert.False(journal.Ready);
    }

    private static Action<CancellationToken> CancelAndThrow(
        CancellationTokenSource cancellation
    ) => token =>
    {
        cancellation.Cancel();
        token.ThrowIfCancellationRequested();
    };

    private static Func<TabularFileWriteRequest, CancellationToken, TabularStoredFile?> CancelSave(
        CancellationTokenSource cancellation
    ) => (_, token) =>
    {
        cancellation.Cancel();
        token.ThrowIfCancellationRequested();

        return null;
    };

    private static TabularFileTarget Target(
        ScriptedStore store,
        ScriptedJournal journal
    ) => TabularFileTarget
        .To(store, "out.csv")
        .WithJournal(journal);

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Row(int Number);

    /// <summary>A storage adapter whose save runs a script; by default it stores the file as requested.</summary>
    private sealed class ScriptedStore : ITabularFileStore
    {
        public Func<TabularFileWriteRequest, CancellationToken, TabularStoredFile?>? OnSave { get; init; }

        public int Saves { get; private set; }

        public async Task<TabularStoredFile> SaveAsync(
            TabularFileWriteRequest request,
            Stream content,
            CancellationToken cancellationToken
        )
        {
            Saves++;
            using var copy = new MemoryStream();
            await content.CopyToAsync(copy, cancellationToken);

            return OnSave is null
                ? new TabularStoredFile(request.ExportId, request.ExportId, request.ByteSize, request.Sha256)
                : OnSave(request, cancellationToken)!;
        }

        public Task DeleteAsync(
            Guid exportId,
            CancellationToken cancellationToken
        ) => Task.CompletedTask;
    }

    /// <summary>An export log whose check, start, and storing step run a script and record the final state.</summary>
    private sealed class ScriptedJournal : IExportJournalHook
    {
        public IReadOnlyList<TabularError> Problems { get; init; } = [];

        public Action<CancellationToken>? OnStart { get; init; }

        public Action<CancellationToken>? OnStoring { get; init; }

        public Guid ExportId { get; } = Guid.NewGuid();

        public bool Started { get; private set; }

        public bool Ready { get; private set; }

        public ReportStatus? Ended { get; private set; }

        public Guid? EndedFileId { get; private set; }

        public Task<IReadOnlyList<TabularError>> CheckAsync(
            CancellationToken cancellationToken
        ) => Task.FromResult(Problems);

        public Task<ExportJournalSession> StartAsync(
            ExportJournalStart start,
            CancellationToken cancellationToken
        )
        {
            OnStart?.Invoke(cancellationToken);
            Started = true;

            return Task.FromResult<ExportJournalSession>(new Session(this));
        }

        private sealed class Session : ExportJournalSession
        {
            private readonly ScriptedJournal _journal;

            public Session(
                ScriptedJournal journal
            )
            {
                _journal = journal;
            }

            public override Guid ExportId => _journal.ExportId;

            public override Task MarkStoringAsync(
                CancellationToken cancellationToken
            )
            {
                _journal.OnStoring?.Invoke(cancellationToken);

                return Task.CompletedTask;
            }

            public override Task MarkReadyAsync(
                TabularStoredFile file,
                CancellationToken cancellationToken
            )
            {
                _journal.Ready = true;

                return Task.CompletedTask;
            }

            public override Task MarkEndedAsync(
                ReportStatus status,
                Guid? fileId
            )
            {
                _journal.Ended = status;
                _journal.EndedFileId = fileId;

                return Task.CompletedTask;
            }

            public override Task<TabularError?> CompleteAsync(
                ExportReport report,
                bool isReadyForDownload
            ) => Task.FromResult<TabularError?>(null);
        }
    }
}
