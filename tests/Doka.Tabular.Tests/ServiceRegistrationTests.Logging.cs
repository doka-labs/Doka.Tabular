using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// The logger factory of the registered formats: with the container switch on, the container's factory wins over the
/// format settings; with it off, the format settings are used exactly as given.
/// </summary>
public sealed partial class ServiceRegistrationTests
{
    [Fact]
    public void TabularServiceOptions_Default_UsesTheContainerServices()
    {
        // Act
        var options = new TabularServiceOptions();

        // Assert
        Assert.True(options.UseContainerServices);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task AddTabular_ContainerLoggerByDefault_LogsToTheContainerInsteadOfTheSettings(
        TabularType type
    )
    {
        // Arrange
        var container = new CapturingLoggerFactory();
        var configured = new CapturingLoggerFactory();
        await using var provider = new ServiceCollection()
            .AddSingleton<ILoggerFactory>(container)
            .AddTabular(options => WithLogger(options, configured))
            .BuildServiceProvider();

        // Act
        var report = await ImportOneLine(provider, type);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.NotEmpty(container.Events);
        Assert.Empty(configured.Events);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task AddTabular_ContainerLoggerAndNullInTheSettings_LogsToTheContainer(
        TabularType type
    )
    {
        // Arrange
        var container = new CapturingLoggerFactory();
        await using var provider = new ServiceCollection()
            .AddSingleton<ILoggerFactory>(container)
            .AddTabular(options => WithLogger(options, null))
            .BuildServiceProvider();

        // Act
        var report = await ImportOneLine(provider, type);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.NotEmpty(container.Events);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task AddTabular_NoContainerLogger_LogsToTheSettings(
        TabularType type
    )
    {
        // Arrange
        var configured = new CapturingLoggerFactory();
        await using var provider = new ServiceCollection()
            .AddTabular(options => WithLogger(options, configured))
            .BuildServiceProvider();

        // Act
        var report = await ImportOneLine(provider, type);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.NotEmpty(configured.Events);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task AddTabular_ContainerServicesOff_LogsToTheSettingsInsteadOfTheContainer(
        TabularType type
    )
    {
        // Arrange
        var container = new CapturingLoggerFactory();
        var configured = new CapturingLoggerFactory();
        await using var provider = new ServiceCollection()
            .AddSingleton<ILoggerFactory>(container)
            .AddTabular(options =>
            {
                options.UseContainerServices = false;
                WithLogger(options, configured);
            })
            .BuildServiceProvider();

        // Act
        var report = await ImportOneLine(provider, type);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.NotEmpty(configured.Events);
        Assert.Empty(container.Events);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task AddTabular_ContainerServicesOffWithNullLoggerFactory_StaysSilentDespiteTheContainerLogger(
        TabularType type
    )
    {
        // Arrange
        var container = new CapturingLoggerFactory();
        await using var provider = new ServiceCollection()
            .AddSingleton<ILoggerFactory>(container)
            .AddTabular(options =>
            {
                options.UseContainerServices = false;
                WithLogger(options, NullLoggerFactory.Instance);
            })
            .BuildServiceProvider();

        // Act
        var report = await ImportOneLine(provider, type);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Empty(container.Events);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task AddTabular_ContainerServicesOffWithNullLogger_ReportsTheConfigurationError(
        TabularType type
    )
    {
        // Arrange
        var container = new CapturingLoggerFactory();
        await using var provider = new ServiceCollection()
            .AddSingleton<ILoggerFactory>(container)
            .AddTabular(options =>
            {
                options.UseContainerServices = false;
                WithLogger(options, null);
            })
            .BuildServiceProvider();

        // Act
        var report = await ImportOneLine(provider, type);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(
            TabularErrorCodes.Configuration.Invalid,
            Assert.Single(report.Errors)
                .Code);
    }

    private static void WithLogger(
        TabularServiceOptions options,
        ILoggerFactory? logger
    )
    {
        var diagnostics = new TabularDiagnosticsOptions { LoggerFactory = logger };
        options.Csv = options.Csv with { Diagnostics = diagnostics };
        options.Excel = options.Excel with { Diagnostics = diagnostics };
    }

    private static Task<ImportReport<Line>> ImportOneLine(
        IServiceProvider provider,
        TabularType type
    ) => provider
        .GetRequiredService<TabularImport>()
        .ImportAsync(Create(type, ["a"]), type, s_map, Token);
}
