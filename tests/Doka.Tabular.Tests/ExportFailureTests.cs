using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Export failures of application functions, of the written values, and of the output: each ends the export with its
/// error and the expected output state.
/// </summary>
public sealed class ExportFailureTests : IDisposable
{
    private static readonly TabularErrorCode s_rule = TabularErrorCode.Create("probe.rule");

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"tabular-{Guid.NewGuid():N}");

    public ExportFailureTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static TabularMap<Value<T>> Map<T>(
        Action<TabularColumnBuilder<T>>? configure = null
    ) => TabularMap
        .For<Value<T>>()
        .Column(x => x.Key, index: 0)
        .Column(x => x.Item, index: 1, configure: configure)
        .Build();

    [Fact]
    public async Task ExportAsync_HeaderOutsideTheEncoding_FailsBeforeTheFirstRecord()
    {
        // Arrange
        var map = TabularMap
            .For<Value<string>>()
            .Column(x => x.Key, index: 0, configure: c => c.Header("Nr"))
            .Column(x => x.Item, index: 1, configure: c => c.Header("李"))
            .Build();

        // Act
        var report = await CsvInstance.ExportAsync(
            [new Value<string>(1, "a")],
            map,
            new MemoryStream(),
            new CsvExportOptions
            {
                Encoding = Encoding.Latin1,
                WriteHeader = true,
            },
            Token);

        // Assert
        var error = report.FatalError!;
        Assert.Equal(TabularErrorCodes.Parsing.InvalidEncoding, error.Code);
        Assert.Equal((1L, null), (error.Location.RowNumber, error.Location.RecordNumber));
        Assert.Equal(0L, report.RowsWritten);
    }

    [Fact]
    public async Task ExportAsync_HeaderInsideTheEncoding_IsWritten()
    {
        // Arrange
        var map = TabularMap
            .For<Value<string>>()
            .Column(x => x.Key, index: 0, configure: c => c.Header("Nr"))
            .Column(x => x.Item, index: 1, configure: c => c.Header("Größe"))
            .Build();

        // Act
        var (_, file) = await CsvInstance.ExportAsync(
            [new Value<string>(1, "a")],
            map,
            new CsvExportOptions
            {
                Encoding = Encoding.Latin1,
                WriteHeader = true,
            },
            Token);

        // Assert
        Assert.Equal("Nr,Größe\r\n1,a", Encoding.Latin1.GetString(TestInput.AllBytes(file!)));
    }

    [Fact]
    public async Task ExportAsync_ThrowingPropertyGetter_IsATechnicalFailureOfTheRecord()
    {
        // Arrange
        var map = TabularMap
            .For<Throwing>()
            .Column(x => x.Key, index: 0)
            .Column(x => x.Broken, index: 1)
            .Build();

        // Act
        var report = await CsvInstance.ExportAsync([new Throwing(1)], map, new MemoryStream(), Token);

        // Assert
        var error = report.FatalError!;
        Assert.Equal(TabularErrorCodes.Callback.Failed, error.Code);
        Assert.Equal(TabularErrorKind.Technical, error.Kind);
        Assert.Equal(1L, error.Location.RecordNumber);
        Assert.Equal(0L, report.RowsWritten);
    }

    [Fact]
    public async Task ExportAsync_ThrowingFieldRuleAlsoOnExport_IsATechnicalFailureAtTheField()
    {
        // Arrange
        var map = Map<int>(c => c.Validate(_ => throw new InvalidOperationException("broken"), alsoOnExport: true));

        // Act
        var report = await CsvInstance.ExportAsync([new Value<int>(1, 5)], map, new MemoryStream(), Token);

        // Assert
        var error = report.FatalError!;
        Assert.Equal(TabularErrorCodes.Callback.Failed, error.Code);
        Assert.Equal("Item", error.Location.PropertyPath?.Value);
        Assert.Equal(0L, report.RowsWritten);
    }

    [Fact]
    public async Task ExportAsync_ViolatedFieldRuleAlsoOnExport_IsADataErrorWithItsCode()
    {
        // Arrange
        var map = Map<int>(c => c.Validate(number => number < 5, s_rule, alsoOnExport: true));

        // Act
        var report = await CsvInstance.ExportAsync([new Value<int>(1, 5)], map, new MemoryStream(), Token);

        // Assert
        var error = report.FatalError ?? Assert.Single(report.Errors);
        Assert.Equal(s_rule, error.Code);
        Assert.Equal(TabularErrorKind.Data, error.Kind);
    }

    [Fact]
    public async Task ExportAsync_ThrowingRuleOfTheBaseTypeAlsoOnExport_IsATechnicalFailure()
    {
        // Arrange
        var map = Map<Wrapped>(c => c.Convert(
            number => new Wrapped(number),
            wrapped => wrapped.Number,
            configure: b => b.Validate(_ => throw new InvalidOperationException("broken"), alsoOnExport: true)));

        // Act
        var report = await CsvInstance.ExportAsync(
            [new Value<Wrapped>(1, new Wrapped(5))],
            map,
            new MemoryStream(),
            Token);

        // Assert
        var error = report.FatalError!;
        Assert.Equal(TabularErrorCodes.Callback.Failed, error.Code);
        Assert.Equal(TabularErrorKind.Technical, error.Kind);
    }

    [Fact]
    public async Task ExportAsync_SatisfiedRuleOfTheBaseTypeAlsoOnExport_WritesTheBaseValue()
    {
        // Arrange
        var map = Map<Wrapped>(c => c.Convert(
            number => new Wrapped(number),
            wrapped => wrapped.Number,
            configure: b => b.Validate(number => number > 0, s_rule, alsoOnExport: true)));

        // Act
        var (_, file) = await CsvInstance.ExportAsync([new Value<Wrapped>(1, new Wrapped(5))], map, Token);

        // Assert
        Assert.Equal("1,5", TestInput.Utf8Text(file!));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_NumberEqualToTheNullText_IsRejected(
        TabularType type
    )
    {
        // Act
        var report = await Export.ExportAsync(
            [new Value<int?>(1, 0)],
            Map<int?>(c => c.NullText("0")),
            new MemoryStream(),
            type,
            new TabularExportOptions(),
            Token);

        // Assert
        var error = report.FatalError ?? Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, error.Code);
        Assert.Equal("Item", error.Location.PropertyPath?.Value);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_NumberOtherThanTheNullText_IsWritten(
        TabularType type
    )
    {
        // Act
        var (_, file) = await Export.ExportAsync(
            [new Value<int?>(1, 10)],
            Map<int?>(c => c.NullText("0")),
            type,
            Token);

        // Assert
        Assert.Equal(["1", "10"], Cells(type, file!)[0]);
    }

    [Fact]
    public async Task ExportAsync_MaskOfANumberInExcel_WritesTheMaskedTextAsTextCell()
    {
        // Act
        var (_, file) = await ExcelInstance.ExportAsync(
            [new Value<int>(1, 12345)],
            Map<int>(c => c
                .ExportOnly()
                .MaskExceptLast(2, '*')),
            Token);

        // Assert
        Assert.Equal(["1", "***45"], Cells(TabularType.Excel, file!)[0]);
        Assert.Equal(["n", "inlineStr"], CellTypes(file!, 1));
    }

    [Fact]
    public async Task ExportAsync_IsolatedSurrogateCharacter_IsAnInvalidFormat()
    {
        // Act
        var report = await CsvInstance.ExportAsync(
            [new Value<char>(1, '\uD800')],
            Map<char>(),
            new MemoryStream(),
            Token);

        // Assert
        var error = report.FatalError ?? Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, error.Code);
        Assert.Equal(0L, report.RowsWritten);
    }

    [Fact]
    public async Task ExportAsync_EmptyTranslationKeyWithoutTranslations_IsAMissingTranslationOfTheConfiguration()
    {
        // Act
        var report = await CsvInstance.ExportAsync(
            [new Value<string?>(1, null)],
            Map<string?>(c => c.EmptyTranslationKey("empty")),
            new MemoryStream(),
            Token);

        // Assert
        var error = report.FatalError ?? Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Translation.Missing, error.Code);
        Assert.Equal(TabularErrorKind.Configuration, error.Kind);
    }

    [Fact]
    public async Task ExportAsync_EmptyTranslationKeyWithItsTranslation_WritesTheTranslation()
    {
        // Act
        var (_, file) = await CsvInstance.ExportAsync(
            [new Value<string?>(1, null)],
            Map<string?>(c => c.EmptyTranslationKey("empty")),
            new CsvExportOptions { Translations = new Dictionary<string, string> { ["empty"] = "-" } },
            Token);

        // Assert
        Assert.Equal("1,-", TestInput.Utf8Text(file!));
    }

    [Fact]
    public async Task ExportAsync_PathWithoutTemporaryBytes_IsAConfigurationErrorWithoutAFile()
    {
        // Arrange
        var path = Path.Combine(_directory, "out.csv");
        var format = new CsvFormat(new CsvFormatOptions { MaxTemporaryBytes = 0 });

        // Act
        var report = await format.ExportAsync([new Value<int>(1, 1)], Map<int>(), path, Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, report.FatalError?.Code);
        Assert.Equal(PathOutputState.NotPublished, report.PathOutput);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_directory));
    }

    [Fact]
    public async Task ExportAsync_PathOfAnExistingDirectory_FailsToPublishAndLeavesNoTemporaryFile()
    {
        // Arrange
        var path = Path.Combine(_directory, "taken");
        Directory.CreateDirectory(path);
        await File.WriteAllTextAsync(Path.Combine(path, "keep"), "x", Token);

        // Act
        var report = await CsvInstance.ExportAsync([new Value<int>(1, 1)], Map<int>(), path, Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Io.Failed, report.FatalError?.Code);
        Assert.Equal(PathOutputState.NotPublished, report.PathOutput);
        Assert.Equal([path], Directory.EnumerateFileSystemEntries(_directory));
    }

    [Fact]
    public async Task ExportAsync_StreamThatFailsToWrite_IsAnIoFailureWithUnknownOutput()
    {
        // Act
        var report = await CsvInstance.ExportAsync([new Value<int>(1, 1)], Map<int>(), new FailingStream(), Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Io.Failed, report.FatalError?.Code);
        Assert.Equal(StreamOutputState.Unknown, report.StreamOutput);
    }

    /// <summary>A writable stream whose every write fails.</summary>
    private sealed class FailingStream : MemoryStream
    {
        public override void Write(
            ReadOnlySpan<byte> buffer
        ) => throw new IOException("disk full");

        public override void Write(
            byte[] buffer,
            int offset,
            int count
        ) => throw new IOException("disk full");

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default
        ) => throw new IOException("disk full");

        public override Task WriteAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken
        ) => throw new IOException("disk full");
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Value<T>(
        int Key,
        T Item
    );

    private sealed record Wrapped(int Number);

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed class Throwing
    {
        public Throwing(
            int key
        )
        {
            Key = key;
        }

        public int Key { get; }

        public string Broken => throw new InvalidOperationException($"property of {Key}");
    }
}
