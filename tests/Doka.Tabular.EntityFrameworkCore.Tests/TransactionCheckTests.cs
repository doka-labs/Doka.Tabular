using System.Data;
using System.Data.Common;
using Doka.Tabular.Csv;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// Before the first row the import checks that the context and its transaction can carry the requested settings:
/// no retrying strategy, a joined transaction that exists and supports savepoints, a valid group size, an isolation
/// level and savepoints the provider supports. A savepoint the provider cannot release stays until the transaction ends.
/// </summary>
public sealed class TransactionCheckTests
{
    private static readonly CsvFormat s_csv = new(new CsvFormatOptions());

    private static readonly CsvImportOptions s_partial = new() { Strategy = ImportStrategy.Partial };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ImportAsync_ContextWithRetryingExecutionStrategy_FailsBeforeWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(
            Builder(
                    sqlite,
                    sqliteOptions
                        => sqliteOptions.ExecutionStrategy(dependencies
                            => new CountedStrategy(dependencies, maxRetryCount: 3)))
                .Options);

        // Act
        var report = await ImportAsync(TestMaps.Upsert(TabularDatabase.ForContext(context)));

        // Assert
        AssertConfigurationError(report, "execution strategy");
        Assert.Equal(0, await CountAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_ContextWithExecutionStrategyWithoutRetries_Imports()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(
            Builder(
                    sqlite,
                    sqliteOptions
                        => sqliteOptions.ExecutionStrategy(dependencies
                            => new CountedStrategy(dependencies, maxRetryCount: 0)))
                .Options);

        // Act
        var report = await ImportAsync(TestMaps.Upsert(TabularDatabase.ForContext(context)));

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 2L), (report.Status, report.RowsImported));
        Assert.Equal(2, await CountAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_DescriptionWhoseContextARunningImportBorrows_FailsTheSecondCallAndKeepsTheFirst()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        var second = new SecondImportOnSave();
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .AddInterceptors(second)
                .Options);

        var target = TestMaps.Upsert(TabularDatabase.ForContext(context));
        second.Target = target;

        // Act
        var report = await ImportAsync(target);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 2L), (report.Status, report.RowsImported));
        AssertConfigurationError(Assert.IsType<ImportReport<UserDto>>(second.Report), "another import call");
        Assert.Equal(2, await CountAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_JoinWithoutActiveTransaction_FailsBeforeWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .Options);

        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(new TabularWriteOptions { JoinExistingTransaction = true });

        // Act
        var report = await ImportAsync(target);

        // Assert
        AssertConfigurationError(report, "active transaction");
        Assert.Equal(0, await CountAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_JoinWithIsolationLevel_FailsBeforeWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .Options);

        await using var transaction = await context.Database.BeginTransactionAsync(Token);
        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(
                new TabularWriteOptions
                {
                    JoinExistingTransaction = true,
                    IsolationLevel = IsolationLevel.Serializable,
                });

        // Act
        var report = await ImportAsync(target);

        // Assert
        AssertConfigurationError(report, "isolation level");
        Assert.Equal(0L, report.RowsPendingCommit);
    }

    [Fact]
    public async Task ImportAsync_CommitGroupSizeBelowOne_FailsBeforeWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .Options);

        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(new TabularWriteOptions { CommitGroupSize = 0 });

        // Act
        var report = await ImportAsync(target);

        // Assert
        AssertConfigurationError(report, "CommitGroupSize");
        Assert.Equal(0, await CountAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_IsolationLevelTheProviderRejects_FailsBeforeWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .Options);

        // WHY: Microsoft.Data.Sqlite supports only Serializable and ReadUncommitted, and promotes ReadCommitted and
        // RepeatableRead; Snapshot is rejected when the transaction starts.
        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(new TabularWriteOptions { IsolationLevel = IsolationLevel.Snapshot });

        // Act
        var report = await ImportAsync(target);

        // Assert
        AssertConfigurationError(report, "Snapshot");
        Assert.Equal(0, await CountAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_UndefinedIsolationLevel_FailsBeforeWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .Options);

        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(new TabularWriteOptions { IsolationLevel = (IsolationLevel)12_345 });

        // Act
        var report = await ImportAsync(target);

        // Assert
        AssertConfigurationError(report, "IsolationLevel has the undefined value 12345.");
        Assert.Equal(0, await CountAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_IsolationLevelTheProviderSupports_Imports()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .Options);

        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(new TabularWriteOptions { IsolationLevel = IsolationLevel.Serializable });

        // Act
        var report = await ImportAsync(target);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 2L), (report.Status, report.RowsImported));
        Assert.Equal(2, await CountAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_StrictImportOnAProviderWithoutSavepoints_FailsBeforeWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(WithoutSavepoints(sqlite));

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv([.. TestMaps.Rows(2)]),
            TestMaps.Users,
            TestMaps.Upsert(TabularDatabase.ForContext(context)),
            Token);

        // Assert
        AssertConfigurationError(report, "savepoints");
        Assert.Equal(0, await CountAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_PartialImportOfSingleRowGroupsOnAProviderWithoutSavepoints_Imports()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(WithoutSavepoints(sqlite));
        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(new TabularWriteOptions { CommitGroupSize = 1 });

        // Act
        var report = await ImportAsync(target);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 2L), (report.Status, report.RowsImported));
        Assert.Equal(2, await CountAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_JoinedTransactionWithoutSavepoints_FailsBeforeWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(WithoutSavepoints(sqlite));
        await using var transaction = await context.Database.BeginTransactionAsync(Token);
        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(new TabularWriteOptions { JoinExistingTransaction = true });

        // Act
        var report = await ImportAsync(target);

        // Assert
        AssertConfigurationError(report, "savepoints");
        Assert.Equal(0L, report.RowsPendingCommit);
    }

    [Fact]
    public async Task ImportAsync_ProviderCannotReleaseARowSavepoint_ImportsEveryRow()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        var release = new FailRelease(new NotSupportedException("Savepoints cannot be released."));
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .AddInterceptors(release)
                .Options);

        // WHY: Without the savepoints EF sets around each save, every release the interceptor sees is one of a row.
        context.Database.AutoSavepointsEnabled = false;

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv([.. TestMaps.Rows(3)]),
            TestMaps.Users,
            TestMaps.Upsert(TabularDatabase.ForContext(context)),
            Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 3L, 3), (report.Status, report.RowsImported, release.Attempts));
        Assert.Equal(3, await CountAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_FailedReleaseOfARowSavepoint_FailsTheStrictImportWithoutWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        var release = new FailRelease(new InvalidOperationException("The connection broke."));
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .AddInterceptors(release)
                .Options);

        // WHY: Without the savepoints EF sets around each save, every release the interceptor sees is one of a row.
        context.Database.AutoSavepointsEnabled = false;

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv([.. TestMaps.Rows(3)]),
            TestMaps.Users,
            TestMaps.Upsert(TabularDatabase.ForContext(context)),
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Persistence.OperationFailed),
            (report.Status, report.FatalError?.Code));

        Assert.Equal(0, await CountAsync(sqlite));
    }

    private static Task<ImportReport<UserDto>> ImportAsync(
        TabularWriteTarget<UserDto> target
    ) => s_csv.ImportAsync(TestMaps.Csv([.. TestMaps.Rows(2)]), TestMaps.Users, target, s_partial, Token);

    private static void AssertConfigurationError(
        ImportReport<UserDto> report,
        string topic
    )
    {
        Assert.Equal((ReportStatus.Failed, 0L), (report.Status, report.RowsImported));
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, error.Code);
        Assert.Contains(topic, error.Message, StringComparison.Ordinal);
    }

    private static async Task<SqliteFile> OpenAsync()
    {
        var sqlite = await SqliteFile.OpenAsync(Token);
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .Options);

        await context.Database.EnsureCreatedAsync(Token);

        return sqlite;
    }

    private static async Task<int> CountAsync(
        SqliteFile sqlite
    )
    {
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .Options);

        return await context.Users.CountAsync(Token);
    }

    private static DbContextOptionsBuilder<TabularTestContext> Builder(
        SqliteFile sqlite,
        Action<SqliteDbContextOptionsBuilder>? sqliteOptions = null
    ) => new DbContextOptionsBuilder<TabularTestContext>().UseSqlite(sqlite.Connection, sqliteOptions);

    private static DbContextOptions<TabularTestContext> WithoutSavepoints(
        SqliteFile sqlite
    ) => Builder(sqlite)
        .ReplaceService<IRelationalTransactionFactory, NoSavepointTransactionFactory>()
        .Options;

    /// <summary>An execution strategy that never retries an exception; only its retry count tells whether it retries.</summary>
    private sealed class CountedStrategy : ExecutionStrategy
    {
        public CountedStrategy(
            ExecutionStrategyDependencies dependencies,
            int maxRetryCount
        ) : base(dependencies, maxRetryCount, TimeSpan.Zero) { }

        protected override bool ShouldRetryOn(
            Exception exception
        ) => false;
    }

    /// <summary>Creates transactions that report no savepoint support, as providers without savepoints do.</summary>

    // WHY: EF creates the factory through its service provider after ReplaceService.
    // ReSharper disable once ClassNeverInstantiated.Local
    private sealed class NoSavepointTransactionFactory : RelationalTransactionFactory
    {
        public NoSavepointTransactionFactory(
            RelationalTransactionFactoryDependencies dependencies
        ) : base(dependencies) { }

        public override RelationalTransaction Create(
            IRelationalConnection connection,
            DbTransaction transaction,
            Guid transactionId,
            IDiagnosticsLogger<DbLoggerCategory.Database.Transaction> logger,
            bool transactionOwned
        ) => new NoSavepointTransaction(
            connection,
            transaction,
            transactionId,
            logger,
            transactionOwned,
            Dependencies.SqlGenerationHelper);
    }

    private sealed class NoSavepointTransaction : RelationalTransaction
    {
        public NoSavepointTransaction(
            IRelationalConnection connection,
            DbTransaction transaction,
            Guid transactionId,
            IDiagnosticsLogger<DbLoggerCategory.Database.Transaction> logger,
            bool transactionOwned,
            ISqlGenerationHelper sqlGenerationHelper
        ) : base(connection, transaction, transactionId, logger, transactionOwned, sqlGenerationHelper) { }

        public override bool SupportsSavepoints => false;
    }

    /// <summary>Starts a second import into the target at the first save, while the first import still borrows it.</summary>
    private sealed class SecondImportOnSave : SaveChangesInterceptor
    {
        public TabularWriteTarget<UserDto>? Target { get; set; }

        public ImportReport<UserDto>? Report { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            Report ??= await ImportAsync(Assert.IsType<TabularWriteTarget<UserDto>>(Target, exactMatch: false));

            return result;
        }
    }

    /// <summary>Fails every release of a savepoint with the given exception before the database runs it.</summary>
    private sealed class FailRelease : DbTransactionInterceptor
    {
        private readonly Exception _exception;

        public FailRelease(
            Exception exception
        )
        {
            _exception = exception;
        }

        public int Attempts { get; private set; }

        public override ValueTask<InterceptionResult> ReleasingSavepointAsync(
            DbTransaction transaction,
            TransactionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default
        )
        {
            Attempts++;

            throw _exception;
        }
    }
}
