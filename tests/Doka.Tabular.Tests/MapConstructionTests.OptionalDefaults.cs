using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Optional constructor parameters without a column take their declared default, also where reflection reports it as
/// null or as the underlying value of an enum.
/// </summary>
public sealed partial class MapConstructionTests
{
    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public enum Priority
    {
        Low = 1,
        High = 2,
    }

    [Fact]
    public async Task ImportAsync_UnmappedOptionalParametersOfEveryDefaultForm_TakeTheirDeclaredDefaults()
    {
        // Arrange
        var map = TabularMap
            .For<Defaults>()
            .Column(x => x.Id, index: 0)
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("7"), map, Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal(new Defaults(7), Assert.Single(report.Items!));
    }

    [Fact]
    public async Task ImportAsync_MappedOptionalParametersOfEveryDefaultForm_TakeTheColumnValues()
    {
        // Arrange
        var map = TabularMap
            .For<Defaults>()
            .Column(x => x.Id, index: 0)
            .Column(x => x.Note, index: 1)
            .Column(x => x.Since, index: 2)
            .Column(x => x.Level, index: 3)
            .Column(x => x.Count, index: 4)
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("7,n,2024-04-01T08:30:00,Low,9"), map, Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal(
            new Defaults(7, "n", new DateTime(2024, 4, 1, 8, 30, 0), Priority.Low, 9),
            Assert.Single(report.Items!));
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Defaults(
        int Id,
        string? Note = null,
        DateTime Since = default,
        Priority Level = Priority.High,
        int? Count = 5
    );
}
