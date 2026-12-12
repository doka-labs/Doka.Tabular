namespace Doka.Tabular.Excel;

internal sealed partial class WorkbookImportSheet<T> : WorkbookImportSheet
{
    private readonly TabularImportDestination<T>? _destination;
    private readonly ImportShape<T> _shape;

    public WorkbookImportSheet(
        ExcelImportSheet<T> handle,
        ImportShape<T> shape,
        TabularImportDestination<T>? destination,
        ExcelSheetImportOptions options
    ) : base(handle, handle.Name, options)
    {
        _shape = shape;
        _destination = destination;
    }

    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public override PreparedImportSheet Prepare(
        ExcelWorkbookImportOptions workbook,
        ExcelImportOptions defaults,
        ImportCall call,
        List<TabularError> errors
    )
    {
        var settings = new ImportSettings
        {
            Strategy = workbook.Strategy ?? defaults.Strategy ?? ImportStrategy.Strict,
            Binding = Options.Binding ?? workbook.Binding ?? defaults.Binding ?? ColumnBinding.ByIndex,
            TrimFields = Options.TrimFields ?? workbook.TrimFields ?? defaults.TrimFields ?? false,
            Culture = Options.Culture ?? workbook.Culture ?? defaults.Culture ?? CultureInfo.InvariantCulture,
            Translations = Options.Translations ?? workbook.Translations ?? defaults.Translations,
            MissingTranslation =
                workbook.MissingTranslation ?? defaults.MissingTranslation ?? MissingTranslationBehavior.Error,
            NormalizeHeader = workbook.NormalizeHeader ?? defaults.NormalizeHeader,
            MaxErrorDetails = workbook.MaxErrorDetails ?? defaults.MaxErrorDetails,
            IncludeRejectedRecordLocations =
                workbook.IncludeRejectedRecordLocations ?? defaults.IncludeRejectedRecordLocations ?? false,
            IncludeItemLocations = workbook.IncludeItemLocations ?? defaults.IncludeItemLocations ?? false,
            SourceKey = Options.SourceKey,
            TargetKeys = _destination?.SourceKeys ?? [],
        };

        if (DefinedEnum.Problem(settings.Binding, nameof(settings.Binding)) is { } bindingProblem)
        {
            errors.Add(TabularError.Configuration(bindingProblem, new TabularErrorLocation { SheetName = Name }));
        }

        var startRow = Options.StartRow ?? 1;
        if (!ExcelReadSettings.IsWithinSheet(startRow, Options.EndRow))
        {
            errors.Add(
                TabularError.Configuration(
                    "StartRow and EndRow must lie within the sheet.",
                    new TabularErrorLocation { SheetName = Name }));
        }

        var context = new ConversionContext(
            TabularFormatKind.Excel,
            settings.Culture,
            settings.TrimFields,
            settings.Translations,
            settings.MissingTranslation);

        List<TabularError> sheetErrors = [];
        if (_destination?.MapProblem(_shape.Map) is { } mapProblem)
        {
            sheetErrors.Add(mapProblem);
        }

        var plan = ImportPlan<T>.Prepare(_shape, settings, context, sheetErrors);
        errors.AddRange(
            sheetErrors.Select(error => error.Location.SheetName is null
                ? error.WithLocation(
                    new TabularErrorLocation
                    {
                        SheetName = Name,
                        ColumnKey = error.Location.ColumnKey,
                        PropertyPath = error.Location.PropertyPath,
                    })
                : error));

        return new Prepared(
            plan,
            _destination?.CreateSink(call),
            settings.IncludeRejectedRecordLocations,
            settings.IncludeItemLocations)
        {
            Name = Name,
            ReadSettings = new ExcelReadSettings(
                startRow,
                Options.EndRow,
                Options.VisibleRowsOnly ?? false,
                settings.Binding != ColumnBinding.ByIndex),
            Context = context,
        };
    }

    private sealed partial class Prepared : PreparedImportSheet
    {
        private readonly bool _includeItemLocations;
        private readonly bool _includeRejectedRecordLocations;
        private readonly ImportPlan<T> _plan;
        private readonly SinkHandle? _sink;

        public Prepared(
            ImportPlan<T> plan,
            IImportSink<T>? sink,
            bool includeRejectedRecordLocations,
            bool includeItemLocations
        )
        {
            _plan = plan;
            _includeRejectedRecordLocations = includeRejectedRecordLocations;
            _includeItemLocations = includeItemLocations;
            _sink = sink is null
                ? null
                : new SinkHandle(sink);
        }

        public override IImportSinkHandle? Sink => _sink;

        /// <summary>
        /// Reads a sheet without target into memory. A sheet with target is read while it is written; when it needs
        /// a check, this first pass reads, converts, and checks every record without keeping the rows. The progress
        /// of the call counts the records of the sheet from here on.
        /// </summary>
        [RequiresDynamicCode(
            "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
        [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
        public override async Task<SheetRun> ReadAsync(
            ExcelPackage package,
            ExcelSheetInfo sheet,
            ErrorCollector errors,
            ProgressReporter? reporter,
            CancellationToken cancellationToken
        )
        {
            Context.Uses1904DateSystem = package.Uses1904DateSystem;
            var outcome = new TableOutcome<T>(_includeRejectedRecordLocations) { Progress = reporter };
            reporter?.Track(outcome);
            var table = new TableStream<T>(_plan, outcome, errors, cancellationToken);
            var run = new Run(this, outcome, table, package, sheet);

            // WHY: The rows checked before a technical abort stay with the workbook report of this sheet.
            LastRun = run;
            if (_sink is not null
                && !table.NeedsCheck)
            {
                return run;
            }

            reporter?.Begin(
                _sink is null
                    ? TabularProgressPhase.Reading
                    : TabularProgressPhase.Checking,
                Name);

            var source = new ExcelSheetSource(package, sheet, ReadSettings, rereads: false);
            await using (source.ConfigureAwait(false))
            {
                if (_sink is null)
                {
                    await ImportEngine
                        .ReadTableAsync(source, _plan, outcome, errors, cancellationToken)
                        .ConfigureAwait(false);
                }
                else
                {
                    await table
                        .CheckAsync(source)
                        .ConfigureAwait(false);
                }
            }

            return run;
        }

        public override object EmptyReport(
            ReportStatus status,
            TabularReportDiagnostics diagnostics
        ) => new ImportReport<T>(
            new ImportReportData(
                status,
                false,
                0,
                0,
                0,
                0,
                0,
                0,
                [],
                0,
                0,
                null,
                diagnostics,
                null),
            _sink is null
                ? []
                : null,
            _sink is null && _includeItemLocations
                ? []
                : null);

        private sealed class SinkHandle : IImportSinkHandle
        {
            public SinkHandle(
                IImportSink<T> sink
            )
            {
                Sink = sink;
            }

            public IImportSink<T> Sink { get; }

            public bool RequiresInputHash => Sink.RequiresInputHash;

            public object TransactionGroup => Sink.TransactionGroup;

            public bool TransactionPerSheet => Sink.TransactionPerSheet;

            public Task<SinkPreparation> PrepareAsync(
                ImportSinkStart start,
                CancellationToken cancellationToken
            ) => Sink.PrepareAsync(start, cancellationToken);

            public Task<SinkPreparation> StartJournalAsync(
                CancellationToken cancellationToken
            ) => Sink.StartJournalAsync(cancellationToken);

            public Task<SinkPreparation> GateAsync(
                Sha256Hash hash,
                long byteSize,
                CancellationToken cancellationToken
            ) => Sink.GateAsync(hash, byteSize, cancellationToken);

            public Task ReleaseAsync() => Sink.ReleaseAsync();

            public Task<IReadOnlyList<TabularError>> FinishAsync(
                ImportReportData report
            ) => Sink.FinishAsync(report);

            public Task DisposeAsync() => Sink
                .DisposeAsync()
                .AsTask();
        }
    }
}
