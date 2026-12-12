using System.Text;

namespace Doka.Tabular.Csv;

/// <summary>
/// Prepared CSV format with defaults, limits, and diagnostics. Instances are immutable and can be shared; every call
/// has its own budgets and state.
/// </summary>
[PublicAPI]
public sealed partial class CsvFormat
{
    private static readonly UTF8Encoding s_utf8 = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    private readonly CsvFormatOptions _options;
    private readonly FormatRuntime _runtime;

    /// <summary>Creates the format.</summary>
    /// <param name="options">Infrastructure, limits, and call defaults.</param>
    public CsvFormat(
        CsvFormatOptions options
    )
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
        _runtime = new FormatRuntime(
            options.Diagnostics,
            options.TimeProvider,
            new ResourceLimits(
                options.ImportBufferBytes,
                options.OutputBufferBytes,
                options.AllowSpill,
                options.TemporaryDirectory ?? Path.GetTempPath(),
                options.MaxTemporaryBytes,
                options.MaxInputBytes,
                options.MaxFieldCharacters,
                null),
            "Doka.Tabular.Csv");

        if (options.Import?.Progress is not null
            || options.Export?.Progress is not null)
        {
            _runtime.Problems.Add(FormatRuntime.ProgressDefaultProblem());
        }
    }

    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    internal async Task<ImportReport<TItem>> RunImportAsync<TItem>(
        ImportInput input,
        ImportShape<TItem> shape,
        TabularImportDestination<TItem>? destination,
        CsvImportOptions? options,
        CancellationToken cancellationToken
    )
    {
        var call = Merge(options);
        List<TabularError> problems = [.. _runtime.Problems];
        if (destination?.MapProblem(shape.Map) is { } mapProblem)
        {
            problems.Add(mapProblem);
        }

        var delimiter = call.Delimiter ?? ',';
        CheckDelimiter(delimiter, problems);
        var candidates = call.DelimiterCandidates is { } requested
            ? CandidatesOf(requested, call.Delimiter, problems)
            : null;

        var settings = ImportSettingsOf(call, destination?.SourceKeys);
        problems.AddRange(settings.EnumProblems());
        if (ErrorCollector.LimitProblem(settings.MaxErrorDetails) is { } limitProblem)
        {
            problems.Add(limitProblem);
        }

        if (ResourceLimits.CallProblem(call.MaxTemporaryBytes) is { } temporaryProblem)
        {
            problems.Add(temporaryProblem);
        }

        var context = new ConversionContext(
            TabularFormatKind.Csv,
            settings.Culture,
            settings.TrimFields,
            settings.Translations,
            settings.MissingTranslation);

        var format = new CsvImportFormat(
            new CsvReadSettings(
                delimiter,
                call.AllowLineBreaksInFields ?? true,
                call.RequireCrLf ?? false,
                call.EmptyLinesAsRecords ?? false,
                call.NeutralizeFormulas ?? false,
                _runtime.Limits.MaxFieldCharacters),
            call.Encoding ?? s_utf8,
            candidates is null
                ? null
                : new CsvDelimiterSearch(
                    candidates,
                    settings.Binding == ColumnBinding.ByIndex
                        ? CsvDelimiterDetector.RecordsWithoutHeader
                        : 1));

        using var scope = _runtime.Scope(
            "import",
            "csv",
            settings.Strategy == ImportStrategy.Strict
                ? "strict"
                : "partial");

        return await ImportRunner
            .RunAsync(
                input,
                format,
                shape,
                settings,
                context,
                destination?.CreateSink(new ImportCall()),
                _runtime.Limits.ForCall(call.AllowSpill, call.MaxTemporaryBytes),
                scope,
                problems,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static ImportSettings ImportSettingsOf(
        CsvImportOptions call,
        IReadOnlyList<TabularSourceKey>? targetKeys
    ) => new()
    {
        Strategy = call.Strategy ?? ImportStrategy.Strict,
        Binding = call.Binding ?? ColumnBinding.ByIndex,
        TrimFields = call.TrimFields ?? false,
        Culture = call.Culture ?? CultureInfo.InvariantCulture,
        Translations = call.Translations,
        MissingTranslation = call.MissingTranslation ?? MissingTranslationBehavior.Error,
        NormalizeHeader = call.NormalizeHeader,
        MaxErrorDetails = call.MaxErrorDetails,
        IncludeRejectedRecordLocations = call.IncludeRejectedRecordLocations ?? false,
        IncludeItemLocations = call.IncludeItemLocations ?? false,
        SourceKey = call.SourceKey,
        TargetKeys = targetKeys ?? [],
        Progress = call.Progress,
    };

    private static void CheckDelimiter(
        char delimiter,
        List<TabularError> problems
    )
    {
        if (delimiter is '"' or '\r' or '\n')
        {
            problems.Add(
                TabularError.Configuration("The delimiter must not be a quote, carriage return, or line feed."));
        }
    }

    /// <summary>Copies the candidates at the start of the call and checks them against the rules of a delimiter.</summary>
    private static char[] CandidatesOf(
        IReadOnlyList<char> requested,
        char? delimiter,
        List<TabularError> problems
    )
    {
        char[] candidates = [.. requested];
        if (delimiter is not null)
        {
            problems.Add(
                TabularError.Configuration("Delimiter and DelimiterCandidates exclude each other; set only one."));
        }

        if (candidates.Length == 0)
        {
            problems.Add(TabularError.Configuration("DelimiterCandidates must name at least one delimiter."));
        }

        if (candidates.Any(candidate => candidate is '"' or '\r' or '\n'))
        {
            problems.Add(
                TabularError.Configuration(
                    "A delimiter candidate must not be a quote, carriage return, or line feed."));
        }

        if (candidates
                .Distinct()
                .Count()
            != candidates.Length)
        {
            problems.Add(TabularError.Configuration("The delimiter candidates must be distinct."));
        }

        return candidates;
    }

    /// <summary>The export encoding must write the delimiter; quote and line breaks are in every supported encoding.</summary>
    private static void CheckEncodable(
        char delimiter,
        Encoding encoding,
        List<TabularError> problems
    )
    {
        var strict = (Encoding)encoding.Clone();
        strict.EncoderFallback = EncoderFallback.ExceptionFallback;
        try
        {
            strict.GetByteCount([delimiter]);
        }
        catch (EncoderFallbackException)
        {
            problems.Add(TabularError.Configuration($"The encoding {encoding.WebName} cannot write the delimiter."));
        }
    }

    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    internal async Task<ExportRunResult> RunExportAsync<TSource>(
        ExportSource<TSource>? source,
        ExportShape<TSource> shape,
        ExportTarget target,
        CsvExportOptions? options,
        CancellationToken cancellationToken
    )
    {
        var call = Merge(options);
        var errors = new ErrorCollector(call.MaxErrorDetails);
        using var scope = _runtime.Scope("export", "csv", "table");
        List<TabularError> configuration = [.. _runtime.Problems];
        if (ErrorCollector.LimitProblem(call.MaxErrorDetails) is { } limitProblem)
        {
            configuration.Add(limitProblem);
        }

        if (ResourceLimits.CallProblem(call.MaxTemporaryBytes) is { } temporaryProblem)
        {
            configuration.Add(temporaryProblem);
        }

        var delimiter = call.Delimiter ?? ',';
        CheckDelimiter(delimiter, configuration);
        CheckEncodable(delimiter, call.Encoding ?? s_utf8, configuration);
        if (source is null)
        {
            configuration.Add(
                TabularError.Configuration(
                    "The query does not support asynchronous enumeration; it would be read synchronously."));
        }

        var settings = ExportSettingsOf(call);
        configuration.AddRange(settings.EnumProblems());
        var context = new ConversionContext(
            TabularFormatKind.Csv,
            settings.Culture,
            false,
            settings.Translations,
            settings.MissingTranslation);

        var plan = ExportPlan<TSource>.Prepare(shape, settings, context, configuration);

        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var errorIndex = 0; errorIndex < configuration.Count; errorIndex++)
        {
            var error = configuration[errorIndex];
            errors.AddFatal(error);
        }

        var reporter = call.Progress is { } progress
            ? new ProgressReporter(progress, cancellationToken)
            : null;

        Func<Stream, CancellationToken, Task<ProduceResult>> produce = configuration.Count > 0
            ? ExportRunner.NothingProduced
            : new TableExport<TSource>(
                source!,
                plan!,
                new CsvWriteSettings(
                    delimiter,
                    call.Encoding ?? s_utf8,
                    call.WriteBom ?? false,
                    call.NeutralizeFormulas ?? false),
                settings.WriteHeader,
                errors,
                reporter).ProduceAsync;

        return await ExportRunner
            .RunAsync(
                target,
                produce,
                errors,
                scope,
                _runtime.Limits.ForCall(call.AllowSpill, call.MaxTemporaryBytes),
                new ExportOutput("csv", TabularType.Csv.ContentType, reporter),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static ExportSettings ExportSettingsOf(
        CsvExportOptions call
    ) => new()
    {
        WriteHeader = call.WriteHeader ?? false,
        Culture = call.Culture ?? CultureInfo.InvariantCulture,
        Translations = call.Translations,
        MissingTranslation = call.MissingTranslation ?? MissingTranslationBehavior.Error,
        ColumnKeys = call.ColumnKeys,
    };

    private CsvImportOptions Merge(
        CsvImportOptions? call
    )
    {
        var defaults = _options.Import ?? new CsvImportOptions();
        if (call is null)
        {
            // WHY: Progress is a setting of the call; the configuration error of a default must not report to it.
            return defaults.Progress is null
                ? defaults
                : defaults with { Progress = null };
        }

        // WHY: A fixed delimiter and candidates exclude each other, so the call that sets one of them replaces both
        // of the format instance; otherwise a default could never be overridden by the other choice.
        var dialect = call.Delimiter is null && call.DelimiterCandidates is null
            ? defaults
            : call;

        return new CsvImportOptions
        {
            Strategy = call.Strategy ?? defaults.Strategy,
            Binding = call.Binding ?? defaults.Binding,
            TrimFields = call.TrimFields ?? defaults.TrimFields,
            Culture = call.Culture ?? defaults.Culture,
            Translations = call.Translations ?? defaults.Translations,
            MissingTranslation = call.MissingTranslation ?? defaults.MissingTranslation,
            NormalizeHeader = call.NormalizeHeader ?? defaults.NormalizeHeader,
            MaxErrorDetails = call.MaxErrorDetails ?? defaults.MaxErrorDetails,
            AllowSpill = call.AllowSpill ?? defaults.AllowSpill,
            MaxTemporaryBytes = call.MaxTemporaryBytes ?? defaults.MaxTemporaryBytes,
            IncludeRejectedRecordLocations =
                call.IncludeRejectedRecordLocations ?? defaults.IncludeRejectedRecordLocations,
            IncludeItemLocations = call.IncludeItemLocations ?? defaults.IncludeItemLocations,
            SourceKey = call.SourceKey ?? defaults.SourceKey,
            Delimiter = dialect.Delimiter,
            DelimiterCandidates = dialect.DelimiterCandidates,
            Encoding = call.Encoding ?? defaults.Encoding,
            AllowLineBreaksInFields = call.AllowLineBreaksInFields ?? defaults.AllowLineBreaksInFields,
            RequireCrLf = call.RequireCrLf ?? defaults.RequireCrLf,
            EmptyLinesAsRecords = call.EmptyLinesAsRecords ?? defaults.EmptyLinesAsRecords,
            NeutralizeFormulas = call.NeutralizeFormulas ?? defaults.NeutralizeFormulas,
            Progress = call.Progress,
        };
    }

    private CsvExportOptions Merge(
        CsvExportOptions? call
    )
    {
        var defaults = _options.Export ?? new CsvExportOptions();
        if (call is null)
        {
            // WHY: Progress is a setting of the call; the configuration error of a default must not report to it.
            return defaults.Progress is null
                ? defaults
                : defaults with { Progress = null };
        }

        return new CsvExportOptions
        {
            WriteHeader = call.WriteHeader ?? defaults.WriteHeader,
            Culture = call.Culture ?? defaults.Culture,
            Translations = call.Translations ?? defaults.Translations,
            MissingTranslation = call.MissingTranslation ?? defaults.MissingTranslation,
            ColumnKeys = call.ColumnKeys ?? defaults.ColumnKeys,
            MaxErrorDetails = call.MaxErrorDetails ?? defaults.MaxErrorDetails,
            AllowSpill = call.AllowSpill ?? defaults.AllowSpill,
            MaxTemporaryBytes = call.MaxTemporaryBytes ?? defaults.MaxTemporaryBytes,
            Delimiter = call.Delimiter ?? defaults.Delimiter,
            Encoding = call.Encoding ?? defaults.Encoding,
            WriteBom = call.WriteBom ?? defaults.WriteBom,
            NeutralizeFormulas = call.NeutralizeFormulas ?? defaults.NeutralizeFormulas,
            Progress = call.Progress,
        };
    }

    private static async Task<ExportReport> Report(
        Task<ExportRunResult> run
    ) => (await run.ConfigureAwait(false)).Report;

    private static async Task<BufferedExportResult> Buffered(
        Task<ExportRunResult> run
    )
    {
        var result = await run.ConfigureAwait(false);

        return new BufferedExportResult(result.Report, result.File);
    }

    /// <summary>A table export into one CSV document.</summary>
    private sealed record TableExport<TSource>(
        ExportSource<TSource> Source,
        ExportPlan<TSource> Plan,
        CsvWriteSettings WriteSettings,
        bool WriteHeader,
        ErrorCollector Errors,
        ProgressReporter? Reporter
    )
    {
        public async Task<ProduceResult> ProduceAsync(
            Stream stream,
            CancellationToken cancellationToken
        )
        {
            var writer = new CsvTableWriter(stream, WriteSettings);

            await using (writer.ConfigureAwait(false))
            {
                Reporter?.Begin(TabularProgressPhase.Writing, null);
                var outcome = await ExportEngine
                    .WriteTableAsync(
                        Source,
                        Plan,
                        WriteHeader,
                        writer,
                        Errors,
                        null,
                        Reporter,
                        cancellationToken)
                    .ConfigureAwait(false);

                return new ProduceResult(outcome.Success, outcome.Canceled, outcome.RowsRead, outcome.RowsWritten);
            }
        }
    }
}
