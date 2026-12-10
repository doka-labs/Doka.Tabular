namespace Doka.Tabular.Tests;

/// <summary>
/// Enum arguments of the column settings: a value outside the declared members is rejected at the call, like every
/// other invalid argument, instead of acting as some member during the conversion.
/// </summary>
public sealed class EnumArgumentTests
{
    private const MidpointRounding UndefinedMode = (MidpointRounding)99;

    private const AmbiguousTimeResolution UndefinedResolution = (AmbiguousTimeResolution)99;

    private static readonly Dictionary<string, Action> s_modeSites = new()
    {
        ["Rounding of decimal"] = () => Map<decimal>(c => c.Rounding(1, UndefinedMode)),
        ["Rounding of decimal?"] = () => Map<decimal?>(c => c.Rounding(1, UndefinedMode)),
        ["SignificantDigitsRounding of double"] =
            () => Map<double>(c => c.SignificantDigitsRounding(1, UndefinedMode)),
        ["SignificantDigitsRounding of double?"] =
            () => Map<double?>(c => c.SignificantDigitsRounding(1, UndefinedMode)),
        ["Rounding of DateOnly"] = () => Map<DateOnly>(c => c.Rounding(TimeSpan.FromDays(1), UndefinedMode)),
        ["Rounding of DateOnly?"] = () => Map<DateOnly?>(c => c.Rounding(TimeSpan.FromDays(1), UndefinedMode)),
        ["Rounding of DateTime"] = () => Map<DateTime>(c => c.Rounding(TimeSpan.FromSeconds(1), UndefinedMode)),
        ["Rounding of DateTime?"] = () => Map<DateTime?>(c => c.Rounding(TimeSpan.FromSeconds(1), UndefinedMode)),
        ["Rounding of DateTimeOffset"] =
            () => Map<DateTimeOffset>(c => c.Rounding(TimeSpan.FromSeconds(1), UndefinedMode)),
        ["Rounding of DateTimeOffset?"] =
            () => Map<DateTimeOffset?>(c => c.Rounding(TimeSpan.FromSeconds(1), UndefinedMode)),
        ["Rounding of TimeOnly"] = () => Map<TimeOnly>(c => c.Rounding(TimeSpan.FromSeconds(1), UndefinedMode)),
        ["Rounding of TimeOnly?"] = () => Map<TimeOnly?>(c => c.Rounding(TimeSpan.FromSeconds(1), UndefinedMode)),
        ["Rounding of TimeSpan"] = () => Map<TimeSpan>(c => c.Rounding(TimeSpan.FromSeconds(1), UndefinedMode)),
        ["Rounding of TimeSpan?"] = () => Map<TimeSpan?>(c => c.Rounding(TimeSpan.FromSeconds(1), UndefinedMode)),
    };

    private static readonly Dictionary<string, Action> s_resolutionSites = new()
    {
        ["DateTime"] = () => Map<DateTime>(c => c.ResolveAmbiguousTime(UndefinedResolution)),
        ["DateTime?"] = () => Map<DateTime?>(c => c.ResolveAmbiguousTime(UndefinedResolution)),
        ["DateTimeOffset"] = () => Map<DateTimeOffset>(c => c.ResolveAmbiguousTime(UndefinedResolution)),
        ["DateTimeOffset?"] = () => Map<DateTimeOffset?>(c => c.ResolveAmbiguousTime(UndefinedResolution)),
    };

    private static readonly Dictionary<string, Action> s_styleSites = new()
    {
        ["decimal"] = () => Map<decimal>(c => c.TextStyle((NumberTextStyle)99)),
        ["decimal?"] = () => Map<decimal?>(c => c.TextStyle((NumberTextStyle)99)),
    };

    private static readonly Dictionary<string, Action> s_unitSites = new()
    {
        ["TimeSpan"] = () => Map<TimeSpan>(c => c.ExcelDuration((ExcelDurationUnit)99)),
        ["TimeSpan?"] = () => Map<TimeSpan?>(c => c.ExcelDuration((ExcelDurationUnit)99)),
    };

    public static TheoryData<string> ModeSites => [.. s_modeSites.Keys];

    public static TheoryData<string> ResolutionSites => [.. s_resolutionSites.Keys];

    public static TheoryData<string> StyleSites => [.. s_styleSites.Keys];

    public static TheoryData<string> UnitSites => [.. s_unitSites.Keys];

    private static TabularMap<Value<T>> Map<T>(
        Action<TabularColumnBuilder<T>> configure
    ) => TabularMap
        .For<Value<T>>()
        .Column(x => x.Key, index: 0)
        .Column(x => x.Item, index: 1, configure: configure)
        .Build();

    [Fact]
    public void Rounding_UndefinedMidpointRuleOnADecimal_ThrowsInsteadOfRoundingTowardZero()
    {
        // Act
        var exception = Record.Exception(() => Map<decimal>(c => c.Rounding(1, UndefinedMode)));

        // Assert
        var argument = Assert.IsType<ArgumentOutOfRangeException>(exception);
        Assert.Equal(("mode", (object?)UndefinedMode), (argument.ParamName, argument.ActualValue));
    }

    [Theory]
    [MemberData(nameof(ModeSites))]
    public void Rounding_UndefinedMidpointRule_ThrowsArgumentOutOfRangeException(
        string site
    )
    {
        // Arrange
        var configure = s_modeSites[site];

        // Act
        var exception = Record.Exception(configure);

        // Assert
        Assert.Equal(
            "mode",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Theory]
    [MemberData(nameof(ResolutionSites))]
    public void ResolveAmbiguousTime_UndefinedResolution_ThrowsArgumentOutOfRangeException(
        string site
    )
    {
        // Arrange
        var configure = s_resolutionSites[site];

        // Act
        var exception = Record.Exception(configure);

        // Assert
        Assert.Equal(
            "resolution",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Theory]
    [MemberData(nameof(StyleSites))]
    public void TextStyle_UndefinedStyle_ThrowsArgumentOutOfRangeException(
        string site
    )
    {
        // Arrange
        var configure = s_styleSites[site];

        // Act
        var exception = Record.Exception(configure);

        // Assert
        Assert.Equal(
            "style",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Theory]
    [MemberData(nameof(UnitSites))]
    public void ExcelDuration_UndefinedUnit_ThrowsArgumentOutOfRangeException(
        string site
    )
    {
        // Arrange
        var configure = s_unitSites[site];

        // Act
        var exception = Record.Exception(configure);

        // Assert
        Assert.Equal(
            "unit",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Value<T>(
        int Key,
        T Item
    );
}
