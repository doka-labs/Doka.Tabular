using Microsoft.Extensions.DependencyInjection;
using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// The time provider of the registered formats: with the container switch on, the container's clock wins over the
/// format settings; with it off, the format settings are used exactly as given.
/// </summary>
public sealed partial class ServiceRegistrationTests
{
    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task AddTabular_ContainerClockByDefault_ReadsTheContainerInsteadOfTheSettings(
        TabularType type
    )
    {
        // Arrange
        var container = new CountingTimeProvider();
        var configured = new CountingTimeProvider();
        await using var provider = new ServiceCollection()
            .AddSingleton<TimeProvider>(container)
            .AddTabular(options => WithClock(options, configured))
            .BuildServiceProvider();

        // Act
        var report = await ImportOneLine(provider, type);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.NotEqual(0, container.Timestamps);
        Assert.Equal(0, configured.Timestamps);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task AddTabular_NoContainerClock_ReadsTheSettings(
        TabularType type
    )
    {
        // Arrange
        var configured = new CountingTimeProvider();
        await using var provider = new ServiceCollection()
            .AddTabular(options => WithClock(options, configured))
            .BuildServiceProvider();

        // Act
        var report = await ImportOneLine(provider, type);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.NotEqual(0, configured.Timestamps);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task AddTabular_ContainerServicesOff_ReadsTheSettingsInsteadOfTheContainer(
        TabularType type
    )
    {
        // Arrange
        var container = new CountingTimeProvider();
        var configured = new CountingTimeProvider();
        await using var provider = new ServiceCollection()
            .AddSingleton<TimeProvider>(container)
            .AddTabular(options =>
            {
                options.UseContainerServices = false;
                WithClock(options, configured);
            })
            .BuildServiceProvider();

        // Act
        var report = await ImportOneLine(provider, type);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.NotEqual(0, configured.Timestamps);
        Assert.Equal(0, container.Timestamps);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task AddTabular_ContainerServicesOffWithSystemClock_IgnoresTheContainerClock(
        TabularType type
    )
    {
        // Arrange
        var container = new CountingTimeProvider();
        await using var provider = new ServiceCollection()
            .AddSingleton<TimeProvider>(container)
            .AddTabular(options =>
            {
                options.UseContainerServices = false;
                WithClock(options, TimeProvider.System);
            })
            .BuildServiceProvider();

        // Act
        var report = await ImportOneLine(provider, type);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(0, container.Timestamps);
    }

    private static void WithClock(
        TabularServiceOptions options,
        TimeProvider clock
    )
    {
        options.Csv = options.Csv with { TimeProvider = clock };
        options.Excel = options.Excel with { TimeProvider = clock };
    }
}
