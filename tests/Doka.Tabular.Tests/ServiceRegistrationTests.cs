using Microsoft.Extensions.DependencyInjection;
using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// The registration in a dependency container: both formats and both entry points resolve as singletons with the
/// given settings, existing registrations win, and a second call adds nothing.
/// </summary>
public sealed partial class ServiceRegistrationTests
{
    private static readonly Type[] s_registeredTypes =
        [typeof(CsvFormat), typeof(ExcelFormat), typeof(TabularImport), typeof(TabularExport)];

    private static readonly TabularMap<Line> s_map = TabularMap
        .For<Line>()
        .Column(x => x.Text, index: 0)
        .Build();

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task AddTabular_WithoutSettings_ImportsThroughTheResolvedEntryPoint(
        TabularType type
    )
    {
        // Arrange
        await using var provider = new ServiceCollection()
            .AddTabular()
            .BuildServiceProvider();

        var import = provider.GetRequiredService<TabularImport>();

        // Act
        var report = await import.ImportAsync(Create(type, ["a"], ["b"]), type, s_map, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Line("a"), new Line("b")], report.Items);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task AddTabular_WithoutSettings_ExportsThroughTheResolvedEntryPoint(
        TabularType type
    )
    {
        // Arrange
        await using var provider = new ServiceCollection()
            .AddTabular()
            .BuildServiceProvider();

        var export = provider.GetRequiredService<TabularExport>();

        // Act
        var (report, file) = await export.ExportAsync([new Line("a")], s_map, type, Token);

        // Assert
        await using var owned = file;
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([["a"]], Cells(type, file!));
    }

    [Fact]
    public async Task AddTabular_ResolvedFromTheRootAndAScope_ReturnsTheSameInstances()
    {
        // Arrange
        await using var provider = new ServiceCollection()
            .AddTabular()
            .BuildServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        // Act
        var root = s_registeredTypes
            .Select(provider.GetRequiredService)
            .ToList();

        var scoped = s_registeredTypes
            .Select(scope.ServiceProvider.GetRequiredService)
            .ToList();

        // Assert
        Assert.All(root.Zip(scoped), pair => Assert.Same(pair.First, pair.Second));
        Assert.Equal(s_registeredTypes, root.Select(instance => instance.GetType()));
    }

    [Fact]
    public void AddTabular_WithoutSettings_RegistersEachTypeOnceAsSingleton()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        var returned = services.AddTabular();

        // Assert
        Assert.Same(services, returned);
        Assert.Equal(s_registeredTypes, services.Select(descriptor => descriptor.ServiceType));
        Assert.All(services, descriptor => Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime));
    }

    [Fact]
    public void AddTabular_CalledTwice_RegistersEachTypeOnce()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddTabular();

        // Act
        services.AddTabular(options => options.Csv = new CsvFormatOptions { MaxInputBytes = 1 });

        // Assert
        Assert.Equal(s_registeredTypes, services.Select(descriptor => descriptor.ServiceType));
    }

    [Fact]
    public async Task AddTabular_CalledTwice_KeepsTheSettingsOfTheFirstCall()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddTabular(options => options.Csv = new CsvFormatOptions { MaxInputBytes = 4 });
        services.AddTabular();
        await using var provider = services.BuildServiceProvider();

        // Act
        var report = await provider
            .GetRequiredService<TabularImport>()
            .ImportAsync(TestInput.Utf8("a\nb\nc"), TabularType.Csv, s_map, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Resource.LimitExceeded, 0L),
            (report.Status, report.FatalError?.Code, report.RowsRead));
    }

    [Fact]
    public async Task AddTabular_CsvSettings_ApplyToTheResolvedFormat()
    {
        // Arrange
        await using var provider = new ServiceCollection()
            .AddTabular(options => options.Csv = new CsvFormatOptions { MaxInputBytes = 4 })
            .BuildServiceProvider();

        // Act
        var report = await provider
            .GetRequiredService<CsvFormat>()
            .ImportAsync(TestInput.Utf8("a\nb\nc"), s_map, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Resource.LimitExceeded, 0L),
            (report.Status, report.FatalError?.Code, report.RowsRead));
    }

    [Fact]
    public async Task AddTabular_ExcelSettings_ApplyToTheResolvedFormat()
    {
        // Arrange
        await using var provider = new ServiceCollection()
            .AddTabular(options => options.Excel = new ExcelFormatOptions { MaxInputBytes = 4 })
            .BuildServiceProvider();

        // Act
        var report = await provider
            .GetRequiredService<ExcelFormat>()
            .ImportAsync(Create(TabularType.Excel, ["a"]), s_map, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Resource.LimitExceeded, 0L),
            (report.Status, report.FatalError?.Code, report.RowsRead));
    }

    [Fact]
    public async Task AddTabular_CsvFormatRegisteredBefore_KeepsItAndTheEntryPointsUseIt()
    {
        // Arrange
        var own = new CsvFormat(new CsvFormatOptions { MaxInputBytes = 4 });
        var services = new ServiceCollection();
        services.AddSingleton(own);
        services.AddTabular();
        await using var provider = services.BuildServiceProvider();

        // Act
        var report = await provider
            .GetRequiredService<TabularImport>()
            .ImportAsync(TestInput.Utf8("a\nb\nc"), TabularType.Csv, s_map, Token);

        // Assert
        Assert.Same(own, provider.GetRequiredService<CsvFormat>());
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(CsvFormat));
        Assert.Equal(TabularErrorCodes.Resource.LimitExceeded, report.FatalError?.Code);
    }

    [Fact]
    public async Task AddTabular_EntryPointRegisteredBefore_KeepsIt()
    {
        // Arrange
        var own = new TabularImport(CsvInstance);
        var services = new ServiceCollection();
        services.AddSingleton(own);
        services.AddTabular();
        await using var provider = services.BuildServiceProvider();

        // Act
        var resolved = provider.GetRequiredService<TabularImport>();

        // Assert
        Assert.Same(own, resolved);
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(TabularImport));
    }

    [Fact]
    public void AddTabular_Configure_RunsOnceDuringTheCall()
    {
        // Arrange
        var calls = 0;

        // Act
        new ServiceCollection().AddTabular(_ => calls++);

        // Assert
        Assert.Equal(1, calls);
    }

    [Fact]
    public void AddTabular_NullServices_ThrowsForServices()
    {
        // Act
        var exception = Record.Exception(() => ((IServiceCollection)null!).AddTabular());

        // Assert
        Assert.Equal(
            "services",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Fact]
    public void AddTabular_NullServicesWithConfigure_ThrowsForServices()
    {
        // Act
        var exception = Record.Exception(() => ((IServiceCollection)null!).AddTabular(_ => { }));

        // Assert
        Assert.Equal(
            "services",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Fact]
    public void AddTabular_NullConfigure_ThrowsForConfigureAndRegistersNothing()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        var exception = Record.Exception(() => services.AddTabular(null!));

        // Assert
        Assert.Equal(
            "configure",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);

        Assert.Empty(services);
    }

    private sealed record Line(string Text);
}
