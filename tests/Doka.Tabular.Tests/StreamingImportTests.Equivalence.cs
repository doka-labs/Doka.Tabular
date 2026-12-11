namespace Doka.Tabular.Tests;

/// <summary>
/// The same import through the earlier and the new path. A forward-only input whose copy may not spill is read into
/// memory before writing, as every import with a target was before; a seekable input is read while the target writes.
/// Report, errors, rejected locations, written rows, and the end of reading must not differ. A partial import without
/// source key always streams, so its reading is compared with the same import without target, which reads into memory:
/// the target only adds its own errors after the errors of reading.
/// </summary>
public sealed partial class StreamingImportTests
{
    private static readonly Dictionary<string, Scenario> s_scenarios = new()
    {
        ["partial-key"] = new Scenario("a\nbad\nb\na\nc\nb", ImportStrategy.Partial, true, null, null),
        ["partial-key-one-detail"] = new Scenario("a\nbad\nb\na\nc\nb", ImportStrategy.Partial, true, 1, null),
        ["partial-key-abort"] = new Scenario("a\nb\n\"c\nd", ImportStrategy.Partial, true, null, null),
        ["partial"] = new Scenario("a\nbad\n\"b\"x\nc\nbad", ImportStrategy.Partial, false, null, null),
        ["partial-abort"] = new Scenario("a\nbad\nb\n\"c\nd", ImportStrategy.Partial, false, null, null),
        ["partial-target-ends"] = new Scenario("a\nb\nbad\nc", ImportStrategy.Partial, false, null, 1),
        ["strict"] = new Scenario("a\nb", ImportStrategy.Strict, false, null, null),
        ["strict-errors"] = new Scenario("a\nbad\nb", ImportStrategy.Strict, false, null, null),
        ["strict-key-duplicate"] = new Scenario("a\nb\na", ImportStrategy.Strict, true, null, null),
        ["strict-target-ends"] = new Scenario("a\nb\nc", ImportStrategy.Strict, false, null, 1),
    };

    public static TheoryData<string> Scenarios => new(s_scenarios.Keys);

    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task ImportAsync_SameScenarioReadIntoMemoryOrWhileWriting_GivesTheSameReportAndRows(
        string id
    )
    {
        // Arrange
        var scenario = s_scenarios[id];
        var inMemory = new StreamingDestination<Line>([], line => line.Text) { FailAfter = scenario.FailAfter };
        var streamed = new StreamingDestination<Line>([], line => line.Text) { FailAfter = scenario.FailAfter };
        var unspilled = new CsvFormat(new CsvFormatOptions { AllowSpill = false });
        var options = new CsvImportOptions
        {
            Strategy = scenario.Strategy,
            SourceKey = scenario.Keyed
                ? _map.Key(x => x.Text)
                : null,
            MaxErrorDetails = scenario.MaxErrorDetails,
            IncludeRejectedRecordLocations = true,
        };

        // Act
        var memoryReport = await unspilled.ImportAsync(
            new ForwardOnlyStream(TestInput.Utf8(scenario.Csv)),
            _map,
            inMemory,
            options,
            TestFiles.Token);

        var streamedReport = await TestFiles.CsvInstance.ImportAsync(
            TestInput.Utf8(scenario.Csv),
            _map,
            streamed,
            options,
            TestFiles.Token);

        // Assert
        Assert.Equal(Describe(memoryReport, inMemory), Describe(streamedReport, streamed));
    }

    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task ImportAsync_SameScenarioWithAndWithoutTarget_ReadsTheSameRecordsRowsAndErrors(
        string id
    )
    {
        // Arrange
        var scenario = s_scenarios[id];
        var streamed = new StreamingDestination<Line>([], line => line.Text) { FailAfter = scenario.FailAfter };
        var options = new CsvImportOptions
        {
            Strategy = scenario.Strategy,
            SourceKey = scenario.Keyed
                ? _map.Key(x => x.Text)
                : null,
            MaxErrorDetails = scenario.MaxErrorDetails,
            IncludeRejectedRecordLocations = true,
        };

        // Act
        var withoutTarget = await TestFiles.CsvInstance.ImportAsync(
            TestInput.Utf8(scenario.Csv),
            _map,
            options,
            TestFiles.Token);

        var streamedReport = await TestFiles.CsvInstance.ImportAsync(
            TestInput.Utf8(scenario.Csv),
            _map,
            streamed,
            options,
            TestFiles.Token);

        // Assert
        var released = withoutTarget.Items!
            .Take(scenario.FailAfter ?? int.MaxValue)
            .ToList();

        Assert.Equal(DescribeReading(withoutTarget, released), DescribeReading(streamedReport, streamed.Written));
        Assert.Equal(
            withoutTarget.TotalErrorCount
            + (scenario.FailAfter is null
                ? 0
                : 1),
            streamedReport.TotalErrorCount);
    }

    /// <summary>
    /// What reading produced: counters, rejected locations, the errors of reading, which come before any error of the
    /// target, and the released rows up to the point where the target in the scenario ends the table.
    /// </summary>
    private static List<string> DescribeReading(
        ImportReport<Line> report,
        IReadOnlyList<Line> rows
    ) =>
    [
        $"read {report.RowsRead}, rejected {report.RowsRejected}",
        .. report
            .Errors
            .Where(error => error.Code != TabularErrorCodes.Persistence.CommitUnknown)
            .Select(error => $"{error.Code} {error.Message} record {error.Location.RecordNumber} row "
                + $"{error.Location.RowNumber} related {error.RelatedLocations.Count}"),
        .. report.RejectedRecordLocations.Select(location => $"rejected {location.RecordNumber}/{location.RowNumber}"),
        .. rows.Select(line => $"row {line.Text}"),
    ];

    private static List<string> Describe(
        ImportReport<Line> report,
        StreamingDestination<Line> destination
    ) =>
    [
        $"status {report.Status}, complete {report.IsComplete}, fatal {report.FatalError?.Code}",
        $"read {report.RowsRead}, imported {report.RowsImported}, rejected {report.RowsRejected}",
        $"errors {report.TotalErrorCount}, omitted {report.OmittedErrorCount}",
        .. report.Errors.Select(error => $"{error.Code} {error.Message} record {error.Location.RecordNumber} row "
            + $"{error.Location.RowNumber} related {error.RelatedLocations.Count}"),
        .. report.RejectedRecordLocations.Select(location => $"rejected {location.RecordNumber}/{location.RowNumber}"),
        .. destination.Written.Select(line => $"written {line.Text}"),
        .. destination.Ends.Select(end => $"end failed {end.ReadFailed}, canceled {end.Canceled}"),
    ];

    private sealed record Scenario(
        string Csv,
        ImportStrategy Strategy,
        bool Keyed,
        int? MaxErrorDetails,
        int? FailAfter
    );
}
