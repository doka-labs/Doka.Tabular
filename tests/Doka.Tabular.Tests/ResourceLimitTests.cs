namespace Doka.Tabular.Tests;

/// <summary>
/// The checks of the resolved resource limits, the size check of a seekable input before reading, and the budget of
/// a temporary file that is deleted more than once.
/// </summary>
public sealed class ResourceLimitTests
{
    private static readonly TabularMap<Line> s_map = TabularMap
        .For<Line>()
        .Column(x => x.Text, index: 0)
        .Build();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(nameof(ResourceLimits.ImportBufferBytes), "Buffer sizes must not be negative.")]
    [InlineData(nameof(ResourceLimits.OutputBufferBytes), "Buffer sizes must not be negative.")]
    [InlineData(nameof(ResourceLimits.MaxTemporaryBytes), "Limits must not be negative.")]
    [InlineData(nameof(ResourceLimits.MaxInputBytes), "Limits must not be negative.")]
    [InlineData(nameof(ResourceLimits.MaxFieldCharacters), "Limits must not be negative.")]
    [InlineData(nameof(ResourceLimits.MaxExpandedBytes), "Limits must not be negative.")]
    [InlineData(nameof(ResourceLimits.TemporaryDirectory), "The temporary directory must not be empty.")]
    public void Problems_OneInvalidLimit_IsTheOnlyProblem(
        string limit,
        string problem
    )
    {
        // Arrange
        var limits = Invalid(limit);

        // Act
        var problems = limits
            .Problems()
            .ToList();

        // Assert
        Assert.Equal([problem], problems);
    }

    [Fact]
    public void Problems_ZeroLimitsAndBuffers_AreValid()
    {
        // Arrange
        var limits = new ResourceLimits(
            0,
            0,
            false,
            "tmp",
            0,
            0,
            0,
            0);

        // Act
        var problems = limits
            .Problems()
            .ToList();

        // Assert
        Assert.Empty(problems);
    }

    [Fact]
    public async Task ImportAsync_SeekableInputLongerThanMaxInputBytes_IsALimitErrorWithoutReading()
    {
        // Arrange
        var input = TestInput.Utf8("a\nb\nc");
        var format = new CsvFormat(new CsvFormatOptions { MaxInputBytes = 4 });

        // Act
        var report = await format.ImportAsync(input, s_map, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Resource.LimitExceeded, 0L),
            (report.Status, report.FatalError?.Code, report.RowsRead));

        Assert.Equal(0, input.Position);
    }

    [Fact]
    public async Task ImportAsync_SeekableInputOfMaxInputBytesAfterItsPosition_IsReadCompletely()
    {
        // Arrange
        var input = TestInput.Utf8("x\na\nb\nc");
        input.Position = 2;
        var format = new CsvFormat(new CsvFormatOptions { MaxInputBytes = 5 });

        // Act
        var report = await format.ImportAsync(input, s_map, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Line("a"), new Line("b"), new Line("c")], report.Items);
    }

    [Fact]
    public void TryDelete_FileDeletedBefore_SucceedsAndReleasesTheBudgetOnlyOnce()
    {
        // Arrange
        var directory = Directory.CreateTempSubdirectory("tabular-tests-")
            .FullName;

        var files = new TemporaryFiles(
            Limits() with
            {
                TemporaryDirectory = directory,
                MaxTemporaryBytes = 10,
            });

        try
        {
            var first = files.Create();
            first.Account(10);
            first.TryDelete();
            var second = files.Create();

            // Act
            // WHY: Only a later reservation shows that the budget was released once, so both form one action.
            var deletedAgain = first.TryDelete();
            second.Account(10);
            var overBudget = Record.Exception(() => second.Account(11));

            // Assert
            Assert.True(deletedAgain);
            Assert.False(File.Exists(first.Path));
            Assert.Equal(
                TabularErrorCodes.Resource.LimitExceeded,
                Assert.IsType<TabularResourceException>(overBudget)
                    .Error.Code);
        }
        finally
        {
            files.CleanupAll();
            Directory.Delete(directory, recursive: true);
        }
    }

    private static ResourceLimits Invalid(
        string limit
    ) => limit switch
    {
        nameof(ResourceLimits.ImportBufferBytes) => Limits() with { ImportBufferBytes = -1 },
        nameof(ResourceLimits.OutputBufferBytes) => Limits() with { OutputBufferBytes = -1 },
        nameof(ResourceLimits.MaxTemporaryBytes) => Limits() with { MaxTemporaryBytes = -1 },
        nameof(ResourceLimits.MaxInputBytes) => Limits() with { MaxInputBytes = -1 },
        nameof(ResourceLimits.MaxFieldCharacters) => Limits() with { MaxFieldCharacters = -1 },
        nameof(ResourceLimits.MaxExpandedBytes) => Limits() with { MaxExpandedBytes = -1 },
        nameof(ResourceLimits.TemporaryDirectory) => Limits() with { TemporaryDirectory = "" },
        _ => throw new ArgumentOutOfRangeException(nameof(limit), limit, "The limit is not known."),
    };

    private static ResourceLimits Limits() => new(
        ResourceLimits.DefaultBufferBytes,
        ResourceLimits.DefaultBufferBytes,
        true,
        Path.GetTempPath(),
        null,
        null,
        null,
        null);

    private sealed record Line(string Text);
}
