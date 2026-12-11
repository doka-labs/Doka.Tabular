using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Configuration errors of the record construction found before the first record: a constructor parameter that
/// matches several mapped properties, and a mapped property that neither the constructor nor a public setter binds.
/// </summary>
public sealed class RecordConstructionTests
{
    [Fact]
    public async Task ImportAsync_ConstructorParameterMatchingTwoProperties_IsAConfigurationErrorBeforeReading()
    {
        // Arrange
        var map = TabularMap
            .For<CaseTwins>()
            .Column(x => x.Code, index: 0, key: ColumnKey.Create("lower"))
            .Column(x => x.CODE, index: 1, key: ColumnKey.Create("upper"))
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("a,b"), map, Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Contains(
            report.Errors,
            error => error.Code == TabularErrorCodes.Configuration.Invalid
                && error.Message.Contains("matches Code and CODE", StringComparison.Ordinal));

        Assert.Equal(0, report.RowsRead);
    }

    [Fact]
    public async Task ImportAsync_PropertyWithoutConstructorParameterOrPublicSetter_IsAConfigurationErrorBeforeReading()
    {
        // Arrange
        var map = TabularMap
            .For<Counter>()
            .Column(x => x.Name, index: 0)
            .Column(x => x.Count, index: 1)
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("a,1"), map, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, error.Code);
        Assert.Contains("property Count of Counter", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, report.RowsRead);
    }

    [Fact]
    public async Task ImportAsync_PropertyWithAPublicSetter_IsSetAfterTheConstructor()
    {
        // Arrange
        var map = TabularMap
            .For<SettableCounter>()
            .Column(x => x.Name, index: 0)
            .Column(x => x.Count, index: 1)
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("a,1"), map, Token);

        // Assert
        var item = Assert.Single(report.Items!);
        Assert.Equal(("a", 1), (item.Name, item.Count));
    }

    // WHY: The two properties differ only by case, which is the case the constructor binding cannot resolve.
    // ReSharper disable once InconsistentNaming
    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed class CaseTwins
    {
        public CaseTwins(
            string code
        )
        {
            Code = code;
            CODE = code;
        }

        public string Code { get; }

        public string CODE { get; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed class Counter
    {
        public Counter(
            string name
        )
        {
            Name = name;
        }

        public string Name { get; }

        public int Count { get; private set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed class SettableCounter
    {
        public SettableCounter(
            string name
        )
        {
            Name = name;
        }

        public string Name { get; }

        public int Count { get; set; }
    }
}
