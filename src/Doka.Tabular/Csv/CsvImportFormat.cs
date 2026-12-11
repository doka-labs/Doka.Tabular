using System.Text;

namespace Doka.Tabular.Csv;

/// <summary>CSV part of an import: content check and record source.</summary>
internal sealed class CsvImportFormat : IImportFormat
{
    private readonly Encoding _encoding;
    private readonly CsvDelimiterSearch? _search;
    private readonly CsvReadSettings _settings;

    /// <summary>Prepares the CSV part.</summary>
    /// <param name="settings">The dialect; its delimiter is replaced by the detected one when candidates are given.</param>
    /// <param name="encoding">The encoding of the input.</param>
    /// <param name="search">The delimiter candidates, or <see langword="null" /> for the delimiter of the settings.</param>
    public CsvImportFormat(
        CsvReadSettings settings,
        Encoding encoding,
        CsvDelimiterSearch? search
    )
    {
        _settings = settings;
        _encoding = encoding;
        _search = search;
    }

    // WHY: The detection reads the start of the input once per candidate before the records are read.
    public bool NeedsSeekableInput => _search is not null;

    public bool ReadsInOrder => true;

    // WHY: The detection ran on the buffered input in the first pass; the second pass reads the same bytes with the
    // delimiter it found instead of detecting again.
    public IImportFormat ForSecondPass(
        IRecordSource first
    ) => _search is not null && first.Delimiter is { } delimiter
        ? new CsvImportFormat(_settings with { Delimiter = delimiter }, _encoding, null)
        : this;

    // WHY: ValueTask; called once per record. FormatImportBenchmarks csv-medium (100,000 rows) allocated 35,466 KB with
    // Task vs 25,308 KB with ValueTask for this contract (2026-12-10, BenchmarkDotNet 0.15.8 ShortRun, .NET 10.0.16).
    public async ValueTask<(IRecordSource? Source, TabularError? Error, IAsyncDisposable? Owned)> OpenAsync(
        PreparedInput input,
        ConversionContext context,
        CancellationToken cancellationToken
    )
    {
        var prefix = new byte[8];
        var length = 0;
        while (length < prefix.Length)
        {
            var read = await input
                .Stream
                .ReadAsync(prefix.AsMemory(length), cancellationToken)
                .ConfigureAwait(false);

            if (read == 0)
            {
                break;
            }

            length += read;
        }

        var head = prefix.AsMemory(0, length);
        if (ContentSignatures.IsZip(head.Span)
            || ContentSignatures.IsCfb(head.Span))
        {
            return (null, TabularError.Create(
                TabularErrorCodes.Schema.FormatMismatch,
                TabularErrorKind.Data,
                ContentSignatures.IsZip(head.Span)
                    ? "CSV was specified, but the content is a ZIP container (for example XLSX)."
                    : "CSV was specified, but the content is a CFB container (for example XLS)."), null);
        }

        if (_encoding.CodePage == Encoding.UTF8.CodePage
            && head.Span.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            head = head[3..];
        }

        if (_search is null)
        {
            return (new CsvRecordSource(new CharReader(input.Stream, _encoding, head), _settings), null, null);
        }

        var detector = new CsvDelimiterDetector(input.Stream, _encoding, head);
        var (delimiter, error) = await detector
            .DetectAsync(_settings, _search, cancellationToken)
            .ConfigureAwait(false);

        return error is null
            ? (new CsvRecordSource(detector.Open(), _settings with { Delimiter = delimiter }), null, null)
            : (null, error, null);
    }
}
