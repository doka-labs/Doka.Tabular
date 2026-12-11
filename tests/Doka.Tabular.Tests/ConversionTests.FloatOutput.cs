using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Output of binary floating point values: native Excel numbers of a float, rounding on export, and export formats
/// whose text no number style of the culture describes.
/// </summary>
public sealed partial class ConversionTests
{
    // WHY: The shortest text of this float, 7.038531E-26, parsed as double and then narrowed gives another float;
    // a run over every float found only it and its negative. The next float up keeps its value that way.
    private static readonly float s_floatThroughDoubleChanges = BitConverter.Int32BitsToSingle(0x15AE43FD);

    [Fact]
    public async Task ExportAsync_FloatWhoseShortestTextChangesThroughDouble_IsAPrecisionLossAsNativeNumber()
    {
        // Act
        var (report, _) = await ExcelInstance.Format.ExportAsync(
            [new Value<float>(s_floatThroughDoubleChanges)],
            Map<float>(),
            Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.PrecisionLoss, report.FatalError?.Code);
        Assert.Equal("The value cannot be stored exactly as a native Excel number.", report.FatalError?.Message);
    }

    [Fact]
    public async Task ExportAsync_FloatWhoseShortestTextChangesThroughDouble_IsWrittenAsCsvText()
    {
        // Act
        var (report, file) = await CsvInstance.ExportAsync(
            [new Value<float>(s_floatThroughDoubleChanges)],
            Map<float>(),
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("7.038531E-26", TestInput.Utf8Text(file!));
    }

    [Fact]
    public async Task ExportAsync_FloatWhoseShortestTextKeepsItThroughDouble_IsANativeNumber()
    {
        // Act
        var (report, file) = await ExcelInstance.Format.ExportAsync(
            [new Value<float>(BitConverter.Int32BitsToSingle(0x15AE43FE))],
            Map<float>(),
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(["n"], CellTypes(file!, 1));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_DoubleWithRounding_WritesTheRoundedValue(
        TabularType type
    )
    {
        // Act
        var (report, file) = await Export.ExportAsync(
            [new Value<double>(1.25)],
            Map<double>(c => c.Rounding(1)),
            type,
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("1.2", Cells(type, file!)[0][0]);
    }

    [Fact]
    public async Task ExportAsync_DoubleExportFormatWithATrailingSign_IsWrittenWhenItKeepsTheValue()
    {
        // Act
        var (report, file) = await Export.ExportAsync(
            [new Value<double>(-12.5)],
            Map<double>(c => c
                .Culture(s_english)
                .ExportFormat("0.00;0.00-")),
            TabularType.Csv,
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("12.50-", Cells(TabularType.Csv, file!)[0][0]);
    }

    [Fact]
    public async Task ExportAsync_DoubleExportFormatWithATrailingSign_IsAPrecisionLossWhenItChangesTheValue()
    {
        // Act
        var (report, file) = await Export.ExportAsync(
            [new Value<double>(-12.25)],
            Map<double>(c => c
                .Culture(s_english)
                .ExportFormat("0.0;0.0-")),
            TabularType.Csv,
            Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.PrecisionLoss, report.FatalError?.Code);
        Assert.Null(file);
    }
}
