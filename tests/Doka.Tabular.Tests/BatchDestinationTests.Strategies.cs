using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

public sealed partial class BatchDestinationTests
{
    private static readonly object?[][] s_oneInvalid = [["A1", 1], ["A2", "x"], ["A3", 3], ["A4", 4]];

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_InvalidRowInStrictImport_WritesNothing(
        TabularType type
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>();

        // Act
        var report = await ImportAsync(
            type,
            s_oneInvalid,
            TabularBatchDestination.For(writer, Batches(2)),
            new TabularImportOptions());

        // Assert
        Assert.Empty(writer.Calls);
        Assert.Equal((ReportStatus.Failed, 0L, 1L), (report.Status, report.RowsImported, report.RowsRejected));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_InvalidRowInPartialImport_WritesTheValidRows(
        TabularType type
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>();

        // Act
        var report = await ImportAsync(type, s_oneInvalid, TabularBatchDestination.For(writer, Batches(2)), Partial);

        // Assert
        Assert.Equal(["write 2", "complete", "write 1", "complete"], writer.Calls);
        Assert.Equal(Articles(1, 3, 4), writer.Stored);
        Assert.Equal(
            (ReportStatus.CompletedWithErrors, 3L, 1L),
            (report.Status, report.RowsImported, report.RowsRejected));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_WriterRejectsARowInPartialImport_ReportsItWithItsCodeAndKeepsTheOthers(
        TabularType type
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>
        {
            Answer = number => number == 1
                ? TabularBatchResult.Rejected([new TabularBatchRejection(1, s_locked)])
                : TabularBatchResult.Written,
        };

        // Act
        var report = await ImportAsync(type, Rows(4), TabularBatchDestination.For(writer, Batches(2)), Partial);

        // Assert
        Assert.Equal(Articles(1, 3, 4), writer.Stored);
        Assert.Equal(
            (ReportStatus.CompletedWithErrors, 3L, 1L, (TabularError?)null),
            (report.Status, report.RowsImported, report.RowsRejected, report.FatalError));

        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (s_locked, TabularErrorKind.Data, (long?)2, (long?)2),
            (error.Code, error.Kind, error.Location.RecordNumber, error.Location.RowNumber));
    }

    [Fact]
    public async Task ImportAsync_WriterRejectsARowInStrictImport_WritesTheOtherBatchesAndAbandonsThem()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>
        {
            Answer = number => number == 1
                ? TabularBatchResult.Rejected([new TabularBatchRejection(0, s_locked)])
                : TabularBatchResult.Written,
        };

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(4),
            TabularBatchDestination.For(writer, Batches(2)),
            new TabularImportOptions());

        // Assert
        Assert.Equal(["write 2", "write 2", "abandon"], writer.Calls);
        Assert.Empty(writer.Stored);
        Assert.Equal(
            (ReportStatus.Failed, 0L, 1L, 0L, (TabularError?)null),
            (report.Status, report.RowsImported, report.RowsRejected, report.RowsUncertain, report.FatalError));

        Assert.Equal(
            s_locked,
            Assert.Single(report.Errors)
                .Code);
    }

    [Fact]
    public async Task ImportAsync_WriterAnswersWithAnEmptyRejectionList_CountsEveryRowAsWritten()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article> { Answer = _ => TabularBatchResult.Rejected([]) };

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(3),
            TabularBatchDestination.For(writer, Batches(2)),
            new TabularImportOptions());

        // Assert
        Assert.Equal(Articles(1, 2, 3), writer.Stored);
        Assert.Equal((ReportStatus.Succeeded, 3L, 0L), (report.Status, report.RowsImported, report.RowsRejected));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_RejectedRecordLocationsRequested_ListsReadAndWriterRejections(
        TabularType type
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>
        {
            Answer = number => number == 1
                ? TabularBatchResult.Rejected([new TabularBatchRejection(1, s_locked)])
                : TabularBatchResult.Written,
        };

        var options = new TabularImportOptions
        {
            Strategy = ImportStrategy.Partial,
            IncludeRejectedRecordLocations = true,
        };

        // Act
        var report = await ImportAsync(type, s_oneInvalid, TabularBatchDestination.For(writer, Batches(2)), options);

        // Assert
        Assert.Equal(2L, report.RowsRejected);
        Assert.Equal(
            [(2L, (long?)2), (3L, 3)],
            report
                .RejectedRecordLocations
                .OrderBy(record => record.RecordNumber)
                .Select(record => (record.RecordNumber, record.RowNumber)));
    }

    [Fact]
    public async Task ImportAsync_RejectedRecordLocationsNotRequested_ListsNoWriterRejection()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>
        {
            Answer = _ => TabularBatchResult.Rejected([new TabularBatchRejection(0, s_locked)]),
        };

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(2),
            TabularBatchDestination.For(writer, Batches(2)),
            Partial);

        // Assert
        Assert.Equal(1L, report.RowsRejected);
        Assert.Empty(report.RejectedRecordLocations);
    }

    [Fact]
    public async Task ImportAsync_ReadAbortInPartialImport_WritesOnlyTheFullBatchesBeforeIt()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>();

        // Act
        var report = await Import.ImportAsync(
            TestInput.Utf8("A1,1\nA2,2\nA3,3\nA4,4\nA5,5\n\"open,6"),
            TabularType.Csv,
            s_map,
            TabularBatchDestination.For(writer, Batches(2)),
            Partial,
            Token);

        // Assert
        Assert.Equal(["write 2", "complete", "write 2", "complete"], writer.Calls);
        Assert.Equal(
            (4L, false, TabularErrorCodes.Parsing.InvalidSyntax),
            (report.RowsImported, report.IsComplete, report.FatalError?.Code));
    }

    [Fact]
    public void Rejected_NullList_ThrowsNamingTheList()
    {
        // Act
        var exception = Record.Exception(() => TabularBatchResult.Rejected(null!));

        // Assert
        Assert.Equal(
            "rejections",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Fact]
    public void Rejected_NullEntry_ThrowsNamingTheList()
    {
        // Act
        var exception = Record.Exception(() => TabularBatchResult.Rejected([null!]));

        // Assert
        Assert.Equal(
            "rejections",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Fact]
    public void TabularBatchRejection_NegativeIndex_ThrowsNamingTheIndex()
    {
        // Act
        var exception = Record.Exception(() => new TabularBatchRejection(-1, s_locked));

        // Assert
        Assert.Equal(
            "index",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Fact]
    public void TabularBatchRejection_NullCode_ThrowsNamingTheCode()
    {
        // Act
        var exception = Record.Exception(() => new TabularBatchRejection(0, null!));

        // Assert
        Assert.Equal(
            "code",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Fact]
    public void TabularBatchRejection_IndexAndCode_KeepsBoth()
    {
        // Act
        var rejection = new TabularBatchRejection(3, s_locked);

        // Assert
        Assert.Equal((3, s_locked), (rejection.Index, rejection.Code));
    }
}
