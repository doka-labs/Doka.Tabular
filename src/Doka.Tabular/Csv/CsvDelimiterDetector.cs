using System.Runtime.ExceptionServices;
using System.Text;

namespace Doka.Tabular.Csv;

/// <summary>
/// Chooses the delimiter of a seekable CSV input from candidates. Every candidate reads the same records at the
/// start of the input with the quoting rules of the reader, so a candidate inside quotes does not count.
/// </summary>
internal sealed class CsvDelimiterDetector
{
    /// <summary>The number of inspected records when the input has no header record.</summary>
    public const int RecordsWithoutHeader = 20;

    private readonly Encoding _encoding;
    private readonly ReadOnlyMemory<byte> _head;
    private readonly long _start;
    private readonly Stream _stream;

    /// <summary>Prepares the detection at the current position of the stream.</summary>
    /// <param name="stream">The seekable input after <paramref name="head" />.</param>
    /// <param name="encoding">The encoding of the input.</param>
    /// <param name="head">The bytes already read before the stream position, without a byte order mark.</param>
    public CsvDelimiterDetector(
        Stream stream,
        Encoding encoding,
        ReadOnlyMemory<byte> head
    )
    {
        _stream = stream;
        _encoding = encoding;
        _head = head;
        _start = stream.Position;
    }

    /// <summary>Returns a reader over the whole input, from the start of the detection.</summary>
    public CharReader Open()
    {
        _stream.Position = _start;

        return new CharReader(_stream, _encoding, _head);
    }

    /// <summary>Chooses the delimiter; the error names why no single candidate fits.</summary>
    public async Task<(char Delimiter, TabularError? Error)> DetectAsync(
        CsvReadSettings settings,
        CsvDelimiterSearch search,
        CancellationToken cancellationToken
    )
    {
        List<char> fitting = [];
        var occurs = false;
        ExceptionDispatchInfo? limit = null;

        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var index = 0; index < search.Candidates.Count; index++)
        {
            var candidate = search.Candidates[index];
            try
            {
                var fit = await InspectAsync(settings with { Delimiter = candidate }, search.Records, cancellationToken)
                    .ConfigureAwait(false);

                occurs |= fit != Fit.Absent;
                if (fit == Fit.Fits)
                {
                    fitting.Add(candidate);
                }
            }
            catch (TabularResourceException exception)
            {
                // WHY: A wrong candidate can join a whole line into one field beyond MaxFieldCharacters; that rules
                // out the candidate, and the limit is reported only when no candidate fits.
                limit ??= ExceptionDispatchInfo.Capture(exception);
            }
        }

        return Decide(search.Candidates, fitting, occurs, limit);
    }

    private static (char Delimiter, TabularError? Error) Decide(
        IReadOnlyList<char> candidates,
        List<char> fitting,
        bool occurs,
        ExceptionDispatchInfo? limit
    )
    {
        if (fitting.Count == 1)
        {
            return (fitting[0], null);
        }

        if (fitting.Count > 1)
        {
            return (candidates[0],
                Mismatch(
                    $"The delimiter is ambiguous: the candidates {Describe(fitting)} each split every inspected record "
                    + "into the same number of fields. Set Delimiter or narrow DelimiterCandidates."));
        }

        limit?.Throw();

        return occurs
            ? (candidates[0],
                Mismatch(
                    $"No delimiter candidate of {Describe(candidates)} splits every inspected record into the same "
                    + "number of fields."))
            : (candidates[0], null);
    }

    /// <summary>Reads the inspected records with one candidate; a broken record does not count for it.</summary>
    private async Task<Fit> InspectAsync(
        CsvReadSettings settings,
        int records,
        CancellationToken cancellationToken
    )
    {
        var source = new CsvRecordSource(Open(), settings);
        int? width = null;
        var same = true;
        var occurs = false;
        for (var inspected = 0; inspected < records; inspected++)
        {
            var read = await source
                .ReadAsync(cancellationToken)
                .ConfigureAwait(false);

            if (read.Kind == RecordReadKind.BrokenRecord)
            {
                continue;
            }

            if (read is not { Kind: RecordReadKind.Record, Record: { } record })
            {
                break;
            }

            var count = record.Cells.Count;
            occurs |= count > 1;
            same &= width is null || width == count;
            width ??= count;
        }

        if (!occurs)
        {
            return Fit.Absent;
        }

        return same
            ? Fit.Fits
            : Fit.Inconsistent;
    }

    private static TabularError Mismatch(
        string message
    ) => TabularError.Create(TabularErrorCodes.Schema.FormatMismatch, TabularErrorKind.Data, message);

    private static string Describe(
        IReadOnlyList<char> candidates
    ) => string.Join(", ", candidates.Select(Describe));

    private static string Describe(
        char candidate
    ) => char.IsControl(candidate) || char.IsWhiteSpace(candidate)
        ? "U+" + ((int)candidate).ToString("X4", CultureInfo.InvariantCulture)
        : "'" + candidate + "'";

    private enum Fit
    {
        Absent,
        Fits,
        Inconsistent,
    }
}
