using System.Diagnostics;
using Microsoft.Extensions.Logging;
using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Failing loggers and activity listeners never change an import, and the diagnostics settings of a format are
/// checked before the first read.
/// </summary>
public sealed class TelemetryFailureTests
{
    private const string ParentSourceName = "Doka.Tabular.Tests.TelemetryFailure";

    private static readonly TabularMap<Line> s_map = TabularMap
        .For<Line>()
        .Column(x => x.Text, index: 0)
        .Build();

    private static readonly ActivitySource s_parents = new(ParentSourceName);

    [Fact]
    public async Task ImportAsync_LoggerFactoryThatCannotCreateALogger_ImportsWithoutLogging()
    {
        // Arrange
        var format = Format(new FailingLoggerFactory(failOnCreate: true));

        // Act
        var report = await format.ImportAsync(TestInput.Utf8("a\nb"), s_map, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Line("a"), new Line("b")], report.Items);
    }

    [Fact]
    public async Task ImportAsync_LoggerWhoseScopeFails_StopsLoggingAndImports()
    {
        // Arrange
        var factory = new FailingLoggerFactory(failOnCreate: false);

        // Act
        var report = await Format(factory)
            .ImportAsync(TestInput.Utf8("a\nb"), s_map, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Line("a"), new Line("b")], report.Items);
        Assert.Equal((1, 0), (factory.Scopes, factory.Entries));
    }

    [Fact]
    public async Task ImportAsync_ActivityListenerThatFailsOnStart_ImportsAndStillLogs()
    {
        // Arrange
        var logger = new CapturingLoggerFactory();
        using var listener = Listener(failOnStart: true);
        using var parent = s_parents.StartActivity();

        // Act
        var report = await Format(logger)
            .ImportAsync(TestInput.Utf8("a\nb"), s_map, Token);

        // Assert
        Assert.NotNull(parent);
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Line("a"), new Line("b")], report.Items);
        Assert.Equal(
            [TabularLogEvents.OperationStarted.Id, TabularLogEvents.OperationCompleted.Id],
            logger.Events.Select(entry => entry.Id.Id));
    }

    [Fact]
    public async Task ImportAsync_ActivityListenerThatFailsOnStop_ImportsAndStillLogs()
    {
        // Arrange
        var logger = new CapturingLoggerFactory();
        using var listener = Listener(failOnStart: false);
        using var parent = s_parents.StartActivity();

        // Act
        var report = await Format(logger)
            .ImportAsync(TestInput.Utf8("a\nb"), s_map, Token);

        // Assert
        Assert.NotNull(parent);
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Line("a"), new Line("b")], report.Items);
        Assert.Equal(
            [TabularLogEvents.OperationStarted.Id, TabularLogEvents.OperationCompleted.Id],
            logger.Events.Select(entry => entry.Id.Id));
    }

    [Fact]
    public async Task ImportAsync_MissingDiagnosticsSettings_IsAConfigurationErrorBeforeReading()
    {
        // Arrange
        var format = new CsvFormat(new CsvFormatOptions { Diagnostics = null });

        // Act
        var report = await format.ImportAsync(TestInput.Utf8("a"), s_map, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, error.Code);
        Assert.Contains("logger factory", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, report.RowsRead);
    }

    [Fact]
    public async Task ImportAsync_MissingTimeProvider_IsAConfigurationErrorBeforeReading()
    {
        // Arrange
        var format = new CsvFormat(new CsvFormatOptions { TimeProvider = null });

        // Act
        var report = await format.ImportAsync(TestInput.Utf8("a"), s_map, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, error.Code);
        Assert.Contains("time provider", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, report.RowsRead);
    }

    [Fact]
    public async Task ImportAsync_RuleThatRunsOutOfMemory_PassesTheExceptionOn()
    {
        // Arrange
        // WHY: An array beyond the supported length fails with OutOfMemoryException without allocating, so the rule
        // fails the same way on every machine.
        var map = TabularMap
            .For<Line>()
            .Column(x => x.Text, index: 0, configure: c => c.Validate(_ => new byte[Array.MaxLength + 1].Length > 0))
            .Build();

        // Act
        var exception = await Record.ExceptionAsync(() => CsvInstance.ImportAsync(TestInput.Utf8("a"), map, Token));

        // Assert
        Assert.IsType<OutOfMemoryException>(exception);
    }

    private static CsvFormat Format(
        ILoggerFactory loggerFactory
    ) => new(
        new CsvFormatOptions
        {
            Diagnostics = new TabularDiagnosticsOptions { LoggerFactory = loggerFactory },
        });

    /// <summary>
    /// A listener that fails only for Tabular activities under a parent of this class, so the imports of other tests
    /// running in parallel are not affected.
    /// </summary>
    private static ActivityListener Listener(
        bool failOnStart
    )
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is TabularDiagnostics.ActivitySourceName or ParentSourceName,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStarted = activity =>
            {
                if (failOnStart && UnderTestParent(activity))
                {
                    throw new InvalidOperationException("listener failure on start");
                }
            },
            ActivityStopped = activity =>
            {
                if (!failOnStart
                    && UnderTestParent(activity))
                {
                    throw new InvalidOperationException("listener failure on stop");
                }
            },
        };

        ActivitySource.AddActivityListener(listener);

        return listener;
    }

    private static bool UnderTestParent(
        Activity activity
    ) => activity.Source.Name == TabularDiagnostics.ActivitySourceName
        && activity.Parent?.Source.Name == ParentSourceName;

    private sealed record Line(string Text);

    /// <summary>A logger factory that fails to create a logger, or whose loggers fail to begin a scope.</summary>
    private sealed class FailingLoggerFactory : ILoggerFactory
    {
        private readonly bool _failOnCreate;

        public FailingLoggerFactory(
            bool failOnCreate
        )
        {
            _failOnCreate = failOnCreate;
        }

        public int Scopes { get; private set; }

        public int Entries { get; private set; }

        public void AddProvider(
            ILoggerProvider provider
        ) { }

        public ILogger CreateLogger(
            string categoryName
        ) => _failOnCreate
            ? throw new InvalidOperationException("logger factory failure")
            : new Logger(this);

        public void Dispose() { }

        private sealed class Logger : ILogger
        {
            private readonly FailingLoggerFactory _owner;

            public Logger(
                FailingLoggerFactory owner
            )
            {
                _owner = owner;
            }

            public IDisposable BeginScope<TState>(
                TState state
            )
                where TState : notnull
            {
                _owner.Scopes++;

                throw new InvalidOperationException("scope failure");
            }

            public bool IsEnabled(
                LogLevel logLevel
            ) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter
            ) => _owner.Entries++;
        }
    }
}
