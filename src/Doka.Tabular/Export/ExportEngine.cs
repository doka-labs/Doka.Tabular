namespace Doka.Tabular;

internal static class ExportEngine
{
    public static Task<TableExportOutcome> WriteTableAsync<TSource>(
        ExportSource<TSource> source,
        ExportPlan<TSource> plan,
        bool writeHeader,
        ITableWriter writer,
        ErrorCollector errors,
        TabularSheetName? sheetName,
        ProgressReporter? reporter,
        CancellationToken cancellationToken
    ) => cancellationToken.IsCancellationRequested
        ? Task.FromResult(new TableExportOutcome(false, true, 0, 0))
        : new TableWrite<TSource>(
            source,
            plan,
            writer,
            errors,
            sheetName,
            reporter,
            cancellationToken).RunAsync(writeHeader);

    /// <summary>One table write: the rows of the source, formatted by the plan, into the writer.</summary>
    private sealed class TableWrite<TSource>
    {
        private readonly CancellationToken _cancellationToken;
        private readonly ErrorCollector _errors;
        private readonly ExportPlan<TSource> _plan;
        private readonly ProgressReporter? _reporter;
        private readonly TabularSheetName? _sheetName;
        private readonly ExportSource<TSource> _source;
        private readonly ITableWriter _writer;
        private long _read;
        private long _written;

        public TableWrite(
            ExportSource<TSource> source,
            ExportPlan<TSource> plan,
            ITableWriter writer,
            ErrorCollector errors,
            TabularSheetName? sheetName,
            ProgressReporter? reporter,
            CancellationToken cancellationToken
        )
        {
            _source = source;
            _plan = plan;
            _writer = writer;
            _errors = errors;
            _sheetName = sheetName;
            _reporter = reporter;
            _cancellationToken = cancellationToken;
        }

        private TableExportOutcome Canceled => new(false, true, _read, _written);

        private TableExportOutcome Failed => new(false, false, _read, _written);

        public async Task<TableExportOutcome> RunAsync(
            bool writeHeader
        )
        {
            try
            {
                return await WriteAsync(writeHeader)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
            {
                return Canceled;
            }
            catch (TabularResourceException resource)
            {
                _errors.AddFatal(resource.Error);

                return Failed;
            }
            catch (TabularRowException rowException)
            {
                _errors.AddFatal(rowException.Error);

                return Failed;
            }

            // WHY: The cancellation the call requested is caught above; any other one is a failure like these.
            catch (Exception exception) when (exception is OperationCanceledException
                or IOException
                or NotSupportedException
                or ObjectDisposedException
                or UnauthorizedAccessException)
            {
                _errors.AddFatal(
                    TabularError.Create(
                        TabularErrorCodes.Io.Failed,
                        TabularErrorKind.Technical,
                        "Writing the output failed.",
                        new TabularErrorLocation { SheetName = _sheetName }));

                return Failed;
            }
        }

        private async Task<TableExportOutcome> WriteAsync(
            bool writeHeader
        )
        {
            // WHY: An empty column selection is the user's choice and gives an empty table; no record could be
            // represented, so the source is not even queried.
            if (_plan.Columns.Count == 0)
            {
                await _writer
                    .CompleteTableAsync(_cancellationToken)
                    .ConfigureAwait(false);

                return new TableExportOutcome(true, false, 0, 0);
            }

            if (writeHeader)
            {
                await _writer
                    .WriteHeaderAsync(_plan.Columns, _cancellationToken)
                    .ConfigureAwait(false);
            }

            var enumerator = _source
                .EnumerateAsync(_cancellationToken)
                .GetAsyncEnumerator(_cancellationToken);

            TableExportOutcome outcome;
            try
            {
                outcome = await WriteRecordsAsync(enumerator)
                    .ConfigureAwait(false);
            }
            catch
            {
                await TryReleaseAsync(enumerator)
                    .ConfigureAwait(false);

                throw;
            }

            return await TryReleaseAsync(enumerator)
                    .ConfigureAwait(false) switch
                {
                    SourceRelease.Released => outcome,
                    SourceRelease.Canceled => Canceled,
                    _ => Failed,
                };
        }

        /// <summary>
        /// Releases the source; an exception of its cleanup ends the export with a report instead of escaping, and an
        /// earlier error stays the fatal error.
        /// </summary>
        private async Task<SourceRelease> TryReleaseAsync(
            IAsyncEnumerator<TSource> enumerator
        )
        {
            try
            {
                await enumerator
                    .DisposeAsync()
                    .ConfigureAwait(false);

                return SourceRelease.Released;
            }

            // WHY: A cancellation of the cleanup while the call is canceled belongs to the call, as in E154.
            catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
            {
                return SourceRelease.Canceled;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                _errors.AddFatal(
                    TabularError.Create(
                        TabularErrorCodes.Callback.Failed,
                        TabularErrorKind.Technical,
                        "The export source threw an exception while it was released.",
                        new TabularErrorLocation { SheetName = _sheetName }));

                return SourceRelease.Failed;
            }
        }

        private async Task<TableExportOutcome> WriteRecordsAsync(
            IAsyncEnumerator<TSource> enumerator
        )
        {
            var cells = new OutputCell[_plan.Columns.Count];
            while (!_cancellationToken.IsCancellationRequested)
            {
                switch (await MoveNextAsync(enumerator)
                    .ConfigureAwait(false))
                {
                    case SourceStep.Next:
                        break;
                    case SourceStep.End:
                        await _writer
                            .CompleteTableAsync(_cancellationToken)
                            .ConfigureAwait(false);

                        return new TableExportOutcome(true, false, _read, _written);
                    case SourceStep.Canceled:
                        return Canceled;
                    case SourceStep.Failed:
                        return Failed;
                    default:
                        throw new UnreachableException("The source step is not handled.");
                }

                _read++;
                if (!await WriteRecordAsync(enumerator.Current, cells)
                    .ConfigureAwait(false))
                {
                    return Failed;
                }

                _written++;
                _reporter?.Exported(_read, _written);
            }

            return Canceled;
        }

        /// <summary>Moves the source on; an exception of the source ends the export.</summary>
        private async Task<SourceStep> MoveNextAsync(
            IAsyncEnumerator<TSource> enumerator
        )
        {
            try
            {
                return await enumerator
                    .MoveNextAsync()
                    .ConfigureAwait(false)
                    ? SourceStep.Next
                    : SourceStep.End;
            }
            catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
            {
                return SourceStep.Canceled;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException and not TabularResourceException)
            {
                _errors.AddFatal(
                    TabularError.Create(
                        TabularErrorCodes.Callback.Failed,
                        TabularErrorKind.Technical,
                        "The export source threw an exception.",
                        new TabularErrorLocation
                        {
                            RecordNumber = _read + 1,
                            SheetName = _sheetName,
                        }));

                return SourceStep.Failed;
            }
        }

        private async Task<bool> WriteRecordAsync(
            TSource record,
            OutputCell[] cells
        )
        {
            if (!_plan.TryFormat(
                record,
                _read,
                _writer,
                _sheetName,
                cells,
                _cancellationToken,
                out var error))
            {
                _errors.AddFatal(error!);

                return false;
            }

            try
            {
                await _writer
                    .WriteRowAsync(cells, _read, _cancellationToken)
                    .ConfigureAwait(false);

                return true;
            }
            catch (TabularRowException rowException)
            {
                _errors.AddFatal(rowException.Error);

                return false;
            }
        }
    }

    private enum SourceRelease
    {
        Released,
        Canceled,
        Failed,
    }

    private enum SourceStep
    {
        Next,
        End,
        Canceled,
        Failed,
    }
}
