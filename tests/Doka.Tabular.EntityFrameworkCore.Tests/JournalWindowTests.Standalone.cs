using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// Standalone journal calls: without a usable model, logger, or context they fail as a result; a deleted export stays
/// deleted, and a cancellation while the store deletes the file cancels the call.
/// </summary>
public sealed partial class JournalWindowTests
{
    [Fact]
    public async Task DeleteImportLogsAsync_JournalWithoutLoggerFactory_FailsWithAConfigurationError()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        var journal = TabularJournal
            .ForFactory(database.Plain)
            .WithOptions(
                new TabularJournalOptions { Diagnostics = new TabularDiagnosticsOptions { LoggerFactory = null } });

        // Act
        var result = await journal.DeleteImportLogsAsync(DateTimeOffset.MaxValue, Token);

        // Assert
        Assert.Equal(
            (JournalCallStatus.Failed, TabularErrorCodes.Configuration.Invalid),
            (result.Status, result.Error?.Code));
    }

    [Fact]
    public async Task DeleteImportLogsAsync_NamedJournalOfAContextFunction_RunsOnThatJournal()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        var journal = TabularJournal.ForFactory(database.Plain.CreateDbContextAsync, JournalName.Create("userImports"));

        // Act
        var result = await journal.DeleteImportLogsAsync(DateTimeOffset.MaxValue, Token);

        // Assert
        Assert.Equal((JournalCallStatus.Succeeded, null), (result.Status, result.Error));
    }

    [Fact]
    public async Task DeleteImportLogsAsync_JournalNameNotInTheModel_FailsWithAConfigurationError()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        var journal = TabularJournal.ForFactory(database.Plain.CreateDbContextAsync, JournalName.Create("missing"));

        // Act
        var result = await journal.DeleteImportLogsAsync(DateTimeOffset.MaxValue, Token);

        // Assert
        Assert.Equal(
            (JournalCallStatus.Failed, TabularErrorCodes.Configuration.Invalid),
            (result.Status, result.Error?.Code));

        Assert.Contains("import journal missing", result.Error?.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DeleteExportLogsAsync_JournalNameNotInTheModel_FailsWithAConfigurationError()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        var journal = TabularJournal.ForFactory(database.Plain, JournalName.Create("userImports"));

        // Act
        var result = await journal.DeleteExportLogsAsync(DateTimeOffset.MaxValue, Token);

        // Assert
        Assert.Equal(
            (JournalCallStatus.Failed, TabularErrorCodes.Configuration.Invalid),
            (result.Status, result.Error?.Code));

        Assert.Contains("export journal userImports", result.Error?.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeleteImportLogsAsync_FailingContextFunction_IsAFailedCallAlsoWithAFailingLogger(
        bool failingLogger
    )
    {
        // Arrange
        var journal = TabularJournal
            .ForFactory<TabularTestContext>(_ => throw new InvalidOperationException("No database."))
            .WithOptions(
                new TabularJournalOptions
                {
                    Diagnostics = new TabularDiagnosticsOptions
                    {
                        LoggerFactory = failingLogger
                            ? new FailingLoggerFactory()
                            : NullLoggerFactory.Instance,
                    },
                });

        // Act
        var result = await journal.DeleteImportLogsAsync(DateTimeOffset.MaxValue, Token);

        // Assert
        Assert.Equal(
            (JournalCallStatus.Failed, TabularErrorCodes.Persistence.OperationFailed),
            (result.Status, result.Error?.Code));
    }

    [Fact]
    public async Task DeleteExportAsync_ExportDeletedBefore_SucceedsWithoutAskingTheStoreAgain()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        var (store, logId) = await ExportThroughTheHookedJournalAsync(database);
        var journal = TabularJournal.ForFactory(database.Plain);
        await journal.DeleteExportAsync(logId, store, Token);
        store.FailDeletes = true;

        // Act
        var repeated = await journal.DeleteExportAsync(logId, store, Token);

        // Assert
        Assert.Equal((JournalCallStatus.Succeeded, null), (repeated.Status, repeated.Error));
    }

    [Fact]
    public async Task DeleteExportAsync_CancellationWhileTheStoreDeletes_IsCanceledAndKeepsTheFile()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        var (store, logId) = await ExportThroughTheHookedJournalAsync(database);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var canceling = new CancelingDeleteStore(store, cancellation);

        // Act
        var result = await TabularJournal
            .ForFactory(database.Plain)
            .DeleteExportAsync(logId, canceling, cancellation.Token);

        // Assert
        Assert.Equal((JournalCallStatus.Canceled, null), (result.Status, result.Error));
        Assert.Single(store.Files);
    }

    /// <summary>A store whose deletion cancels the call, as a store that observes the token does.</summary>
    private sealed class CancelingDeleteStore : ITabularFileStore
    {
        private readonly CancellationTokenSource _cancellation;
        private readonly MemoryFileStore _store;

        public CancelingDeleteStore(
            MemoryFileStore store,
            CancellationTokenSource cancellation
        )
        {
            _store = store;
            _cancellation = cancellation;
        }

        public Task<TabularStoredFile> SaveAsync(
            TabularFileWriteRequest request,
            Stream content,
            CancellationToken cancellationToken
        ) => _store.SaveAsync(request, content, cancellationToken);

        public Task DeleteAsync(
            Guid exportId,
            CancellationToken cancellationToken
        )
        {
            _cancellation.Cancel();

            throw new OperationCanceledException(_cancellation.Token);
        }
    }

    /// <summary>A logger factory whose loggers cannot be created, like a broken logging setup.</summary>
    private sealed class FailingLoggerFactory : ILoggerFactory
    {
        public void AddProvider(
            ILoggerProvider provider
        ) { }

        public ILogger CreateLogger(
            string categoryName
        ) => throw new InvalidOperationException("The logger cannot be created.");

        public void Dispose() { }
    }
}
