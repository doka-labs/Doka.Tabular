using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Application functions while a record is built: a custom conversion or a rule over several fields that throws
/// unexpectedly ends the import, a technical failure stops the remaining fields of the record, and a rule over
/// several fields runs only when its fields converted.
/// </summary>
public sealed class RecordCallbackTests
{
    [Fact]
    public async Task ImportAsync_CustomConversionThatThrowsUnexpectedly_IsATechnicalErrorOfItsColumn()
    {
        // Arrange
        var map = TabularMap
            .For<Pair>()
            .Column(x => x.Name, index: 0)
            .Column(
                x => x.Count,
                index: 1,
                configure: c => c.Convert<string, int>(
                    read: text => text == "boom"
                        ? throw new InvalidOperationException("conversion failure")
                        : int.Parse(text, CultureInfo.InvariantCulture),
                    write: value => value.ToString(CultureInfo.InvariantCulture)))
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("a,1\nb,boom\nc,3"),
            map,
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(
            (TabularErrorCodes.Callback.Failed, TabularErrorKind.Technical, 2L, 1),
            (report.FatalError?.Code, report.FatalError!.Kind, report.FatalError.Location.RowNumber!.Value,
                report.FatalError.Location.ColumnIndex!.Value));

        Assert.Equal([new Pair("a", 1)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_CustomConversionWithAnExpectedException_RejectsOnlyThatRow()
    {
        // Arrange
        var map = TabularMap
            .For<Pair>()
            .Column(x => x.Name, index: 0)
            .Column(
                x => x.Count,
                index: 1,
                configure: c => c.Convert<string, int>(
                    read: text => int.Parse(text, CultureInfo.InvariantCulture),
                    write: value => value.ToString(CultureInfo.InvariantCulture)))
            .Expect<FormatException>(TabularErrorCode.Create("count.invalid"))
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("a,1\nb,boom\nc,3"),
            map,
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            Token);

        // Assert
        Assert.Equal(ReportStatus.CompletedWithErrors, report.Status);
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            ("count.invalid", TabularErrorKind.Data, 2L),
            (error.Code.Value, error.Kind, error.Location.RowNumber!.Value));

        Assert.Equal([new Pair("a", 1), new Pair("c", 3)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_TechnicalFailureOfAField_DoesNotReadTheLaterFieldsOfTheRecord()
    {
        // Arrange
        var laterReads = 0;
        var map = TabularMap
            .For<Pair>()
            .Column(
                x => x.Name,
                index: 0,
                configure: c => c.Convert<string, string>(
                    read: text => text == "boom"
                        ? throw new InvalidOperationException("conversion failure")
                        : text,
                    write: value => value))
            .Column(
                x => x.Count,
                index: 1,
                configure: c => c.Validate(_ =>
                {
                    laterReads++;

                    return true;
                }))
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("a,1\nboom,2"), map, Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Callback.Failed, report.FatalError?.Code);
        Assert.Equal(1, laterReads);
    }

    [Fact]
    public async Task ImportAsync_RuleOverSeveralFieldsThatThrows_IsATechnicalErrorOfTheRecord()
    {
        // Arrange
        var map = TabularMap
            .For<Range>()
            .Column(x => x.From, index: 0)
            .Column(x => x.To, index: 1)
            .Validate(
                x => x.From,
                x => x.To,
                (from, to) => from <= to
                    ? true
                    : throw new InvalidOperationException("rule failure"))
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("1,2\n3,1"),
            map,
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(
            (TabularErrorCodes.Callback.Failed, TabularErrorKind.Technical, 2L),
            (report.FatalError?.Code, report.FatalError!.Kind, report.FatalError.Location.RowNumber!.Value));

        Assert.Equal([new Range(1, 2)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_RuleOverSeveralFieldsWithAFailedField_IsNotRunForThatRecord()
    {
        // Arrange
        var ruleRuns = 0;
        var map = TabularMap
            .For<Range>()
            .Column(x => x.From, index: 0)
            .Column(x => x.To, index: 1)
            .Validate(
                x => x.From,
                x => x.To,
                (from, to) =>
                {
                    ruleRuns++;

                    return from <= to;
                })
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("1,2\nx,1\n3,1"),
            map,
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            Token);

        // Assert
        Assert.Equal(2, ruleRuns);
        Assert.Equal(
            [(TabularErrorCodes.Conversion.InvalidFormat, 2L), (TabularErrorCodes.Validation.Failed, 3L)],
            report.Errors.Select(error => (error.Code, error.Location.RowNumber!.Value)));

        Assert.Equal([new Range(1, 2)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_RuleOverAnExportOnlyField_IsNotRunOnImport()
    {
        // Arrange
        var ruleRuns = 0;
        var map = TabularMap
            .For<Window>()
            .Column(x => x.From, index: 0)
            .Column(x => x.To, index: 1, configure: c => c.ExportOnly())
            .Validate(
                x => x.From,
                x => x.To,
                (from, to) =>
                {
                    ruleRuns++;

                    return from <= to;
                })
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("5,1"), map, Token);

        // Assert
        Assert.Equal(0, ruleRuns);
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            (5, 0),
            (Assert.Single(report.Items!)
                .From, report.Items![0].To));
    }

    private sealed record Pair(
        string Name,
        int Count
    );

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed record Window(int From)
    {
        public int To { get; init; }
    }

    private sealed record Range(
        int From,
        int To
    );
}
