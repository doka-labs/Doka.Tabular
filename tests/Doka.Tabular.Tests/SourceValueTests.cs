using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// The released source value of a field error for the native cells of a workbook, and the location of an error of a
/// field whose optional header is not in the file.
/// </summary>
public sealed class SourceValueTests
{
    private static readonly ExcelImportOptions s_partial = new() { Strategy = ImportStrategy.Partial };

    [Fact]
    public async Task ImportAsync_RejectedNumberCellWithItsSourceValue_ReleasesTheInvariantNumberText()
    {
        // Arrange
        var map = TabularMap
            .For<Amount>()
            .Column(
                x => x.Value,
                index: 0,
                configure: c => c
                    .IncludeSourceValue()
                    .Validate(value => value < 1m))
            .Build();

        // Act
        var report = await ExcelInstance.Format.ImportAsync(
            Workbook(("Sheet1", [[1.5m], [0.5m]])),
            map,
            s_partial,
            Token);

        // Assert
        Assert.Equal(
            "1.5",
            Assert.Single(report.Errors)
                .SourceValue);

        Assert.Equal([new Amount(0.5m)], report.Items);
    }

    [Theory]
    [InlineData(true, "TRUE")]
    [InlineData(false, "FALSE")]
    public async Task ImportAsync_RejectedBooleanCellWithItsSourceValue_ReleasesTheBooleanText(
        bool cell,
        string sourceValue
    )
    {
        // Arrange
        var map = TabularMap
            .For<Flag>()
            .Column(
                x => x.Value,
                index: 0,
                configure: c => c
                    .IncludeSourceValue()
                    .Validate(value => value != cell))
            .Build();

        // Act
        var report = await ExcelInstance.Format.ImportAsync(
            Workbook(("Sheet1", [[cell], [!cell]])),
            map,
            s_partial,
            Token);

        // Assert
        Assert.Equal(
            sourceValue,
            Assert.Single(report.Errors)
                .SourceValue);

        Assert.Equal([new Flag(!cell)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_RejectedMissingCellWithItsSourceValue_ReleasesNoSourceValue()
    {
        // Arrange
        var map = TabularMap
            .For<Pair>()
            .Column(x => x.Name, index: 0)
            .Column(
                x => x.Note,
                index: 1,
                configure: c => c
                    .IncludeSourceValue()
                    .Required())
            .Build();

        // Act
        var report = await ExcelInstance.Format.ImportAsync(
            Workbook(("Sheet1", [["a"], ["b", "n"]])),
            map,
            s_partial,
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.MissingValue, error.Code);
        Assert.Null(error.SourceValue);
        Assert.Equal([new Pair("b", "n")], report.Items);
    }

    [Fact]
    public async Task ImportAsync_RequiredFieldWhoseOptionalHeaderIsMissing_IsAnErrorWithoutColumn()
    {
        // Arrange
        var map = TabularMap
            .For<Pair>()
            .Column(x => x.Name, index: 0, configure: c => c.Header("Name"))
            .Column(
                x => x.Note,
                index: 1,
                configure: c => c
                    .Header("Note")
                    .OptionalHeader()
                    .Required())
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("Name\na"),
            map,
            new CsvImportOptions { Binding = ColumnBinding.ByHeaderName },
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (TabularErrorCodes.Conversion.MissingValue, 2L, null, "Note"),
            (error.Code, error.Location.RowNumber!.Value, error.Location.ColumnIndex,
                error.Location.PropertyPath?.Value));
    }

    private sealed record Amount(decimal Value);

    private sealed record Flag(bool Value);

    private sealed record Pair(
        string Name,
        string? Note
    );
}
