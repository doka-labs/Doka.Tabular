using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>Rules over 3 to 8 fields pass their fields in order, their code, and their export flag.</summary>
public sealed class CrossRuleTests
{
    private static readonly TabularErrorCode s_rule = TabularErrorCode.Create("probe.crossRule");

    private static readonly Eight[] s_counting =
    [
        new(
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8),
    ];

    public static TheoryData<int> Arities => [3, 4, 5, 6, 7, 8];

    [Theory]
    [MemberData(nameof(Arities))]
    public async Task ImportAsync_RuleOverSeveralFields_ReceivesTheValuesInTheOrderOfItsFields(
        int arity
    )
    {
        // Arrange
        List<int> received = [];
        var map = MapWith(
            arity,
            values =>
            {
                received.AddRange(values);

                return true;
            },
            alsoOnExport: false);

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("1,2,3,4,5,6,7,8"), map, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(Enumerable.Range(1, arity), received);
    }

    [Theory]
    [MemberData(nameof(Arities))]
    public async Task ImportAsync_ViolatedRuleOverSeveralFields_RejectsTheRecordWithItsCode(
        int arity
    )
    {
        // Arrange
        var map = MapWith(arity, values => values[0] < values[^1], alsoOnExport: false);

        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("1,2,3,4,5,6,7,8\n9,2,3,4,5,6,7,8"),
            map,
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(s_rule, error.Code);
        Assert.Equal(2L, error.Location.RecordNumber);
        Assert.Equal([1], report.Items!.Select(item => item.A));
    }

    [Theory]
    [MemberData(nameof(Arities))]
    public async Task ExportAsync_ViolatedRuleOverSeveralFieldsAlsoOnExport_FailsWithItsCode(
        int arity
    )
    {
        // Arrange
        var map = MapWith(arity, _ => false, alsoOnExport: true);

        // Act
        var report = await CsvInstance.ExportAsync(s_counting, map, new MemoryStream(), Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(s_rule, (report.FatalError ?? Assert.Single(report.Errors)).Code);
    }

    [Theory]
    [MemberData(nameof(Arities))]
    public async Task ExportAsync_RuleOverSeveralFieldsOnlyOnImport_DoesNotRunOnExport(
        int arity
    )
    {
        // Arrange
        var map = MapWith(arity, _ => false, alsoOnExport: false);

        // Act
        var (report, file) = await CsvInstance.ExportAsync(s_counting, map, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("1,2,3,4,5,6,7,8", TestInput.Utf8Text(file!));
    }

    [Fact]
    public async Task ExportAsync_SatisfiedRuleOverSeveralFieldsAlsoOnExport_WritesTheRecord()
    {
        // Arrange
        var map = MapWith(8, values => values[0] < values[^1], alsoOnExport: true);

        // Act
        var (report, file) = await CsvInstance.ExportAsync(s_counting, map, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("1,2,3,4,5,6,7,8", TestInput.Utf8Text(file!));
    }

    [Fact]
    public async Task ExportAsync_ThrowingRuleOverSeveralFieldsAlsoOnExport_IsATechnicalFailureAtItsFields()
    {
        // Arrange
        var map = MapWith(3, _ => throw new InvalidOperationException("broken"), alsoOnExport: true);

        // Act
        var report = await CsvInstance.ExportAsync(s_counting, map, new MemoryStream(), Token);

        // Assert
        var error = report.FatalError!;
        Assert.Equal(TabularErrorCodes.Callback.Failed, error.Code);
        Assert.Equal(TabularErrorKind.Technical, error.Kind);
        Assert.Equal("A", error.Location.PropertyPath?.Value);
        Assert.Equal(0L, report.RowsWritten);
    }

    [Fact]
    public void Build_RuleOverAnUnmappedProperty_IsAConfigurationError()
    {
        // Arrange
        var builder = TabularMap
            .For<Eight>()
            .Column(x => x.A, index: 0)
            .Column(x => x.B, index: 1)
            .Validate(x => x.A, x => x.B, x => x.C, (_, _, _) => true);

        // Act
        var exception = Record.Exception(builder.Build);

        // Assert
        var error = Assert.Single(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors);

        Assert.Equal(TabularErrorCodes.Configuration.Invalid, error.Code);
        Assert.Contains("property C, which is not mapped", error.Message, StringComparison.Ordinal);
    }

    private static TabularMap<Eight> MapWith(
        int arity,
        Func<int[], bool> rule,
        bool alsoOnExport
    )
    {
        var builder = TabularMap
            .For<Eight>()
            .Column(x => x.A, index: 0)
            .Column(x => x.B, index: 1)
            .Column(x => x.C, index: 2)
            .Column(x => x.D, index: 3)
            .Column(x => x.E, index: 4)
            .Column(x => x.F, index: 5)
            .Column(x => x.G, index: 6)
            .Column(x => x.H, index: 7);

        return (arity switch
        {
            3 => builder.Validate(x => x.A, x => x.B, x => x.C, (a, b, c) => rule([a, b, c]), s_rule, alsoOnExport),
            4 => builder.Validate(
                x => x.A,
                x => x.B,
                x => x.C,
                x => x.D,
                (a, b, c, d) => rule([a, b, c, d]),
                s_rule,
                alsoOnExport),
            5 => builder.Validate(
                x => x.A,
                x => x.B,
                x => x.C,
                x => x.D,
                x => x.E,
                (a, b, c, d, e) => rule([a, b, c, d, e]),
                s_rule,
                alsoOnExport),
            6 => builder.Validate(
                x => x.A,
                x => x.B,
                x => x.C,
                x => x.D,
                x => x.E,
                x => x.F,
                (a, b, c, d, e, f) => rule([a, b, c, d, e, f]),
                s_rule,
                alsoOnExport),
            7 => builder.Validate(
                x => x.A,
                x => x.B,
                x => x.C,
                x => x.D,
                x => x.E,
                x => x.F,
                x => x.G,
                (a, b, c, d, e, f, g) => rule([a, b, c, d, e, f, g]),
                s_rule,
                alsoOnExport),
            8 => builder.Validate(
                x => x.A,
                x => x.B,
                x => x.C,
                x => x.D,
                x => x.E,
                x => x.F,
                x => x.G,
                x => x.H,
                (a, b, c, d, e, f, g, h) => rule([a, b, c, d, e, f, g, h]),
                s_rule,
                alsoOnExport),
            _ => throw new ArgumentOutOfRangeException(nameof(arity), arity, "A rule has 3 to 8 fields here."),
        }).Build();
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Eight(
        int A,
        int B,
        int C,
        int D,
        int E,
        int F,
        int G,
        int H
    );
}
