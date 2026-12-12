# Changelog

All notable changes to this project are documented in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow the rules in [Versioning](VERSIONING.md).

## [Unreleased]

## [1.2.0] - 2026-12-12

### Added

- `IncludeItemLocations` in the CSV, Excel, workbook, and common import
  options lists every item of `ImportReport<T>.Items` with the record and row
  number it was read from in `ImportReport<T>.ItemLocations`, as
  `TabularItemLocation<T>` entries that carry the same instances in the same
  order. The list follows `Items`: empty after a strict failure, the records
  kept by the source-key check, the committed items of an EF Core target with
  `ReturnItems`, and `null` without the option, with a batch destination, and
  with an EF Core target without `ReturnItems`.
- `TabularBatchDestination.ForLocated` with a writer or a function over
  `TabularItemLocation<T>` passes each record of a batch destination with the
  record and row number it was read from, so a store that streams the records
  keeps their source coordinates; batches, rejections, and completion follow
  the rules of `TabularBatchDestination.For`.
- `AllowSpill` and `MaxTemporaryBytes` in the CSV, Excel, workbook, and common
  import and export options restrict spilling for one call: an unset value
  comes from the format options, `false` forbids temporary files that the
  format allows, `true` cannot allow them where the format forbids them, and
  the lower limit applies. A negative limit of a call is a configuration
  error.

### Security

- A spilled import or export buffer is no longer a plain file with the default
  rights: on Linux and macOS it is created with mode `0600`, its content is
  encrypted with AES-GCM under a key held only in memory, and it is opened with
  `DeleteOnClose`. In 1.1.0 and before, other local users could read the raw
  content of an upload in a shared temporary directory, and a crash left it
  readable on the disk. The temporary file of a path export, which becomes the
  published file, is unchanged.

## [1.1.0] - 2026-12-11

### Added

- Both packages support .NET 11 and EF Core 11 alongside .NET 10 and EF Core
  10: they target `net10.0` and `net11.0` in the same `1.x` line.
  `Doka.Tabular.EntityFrameworkCore` depends on
  `Microsoft.EntityFrameworkCore.Relational` 11.0.1 on .NET 11, and
  `Doka.Tabular` has no package dependency there, because .NET 11 contains the
  Microsoft.Extensions abstractions it uses.
- `Doka.Tabular.EntityFrameworkCore` is qualified on PostgreSQL 15, 16, 17,
  18, and 19 with EF Core 10 and 11, previously on PostgreSQL 18 only. With
  EF Core 11 on PostgreSQL 15, the application names its server version with
  `SetPostgresVersion(15, 0)`, because `Npgsql.EntityFrameworkCore.PostgreSQL`
  11 assumes PostgreSQL 16.
- `Progress` in the CSV, Excel, workbook, and common import and export
  options receives `TabularProgress` reports with the phase (`Reading`,
  `Checking`, `Writing`, `Completed`), rows read, rejected, and written, the
  bytes read and total of the input where known, and the sheet of a workbook:
  at each phase change, every 1000 records, after each commit group or batch,
  and once at the end with the counters of the report. An exception of the
  callback fails the call with `tabular.callback.failed`; a progress in the
  defaults of a format instance is a configuration error.
- `AddTabular()` and `AddTabular(Action<TabularServiceOptions>)` on
  `IServiceCollection` register `CsvFormat`, `ExcelFormat`, `TabularImport`,
  and `TabularExport` as singletons; with
  `TabularServiceOptions.UseContainerServices`, on by default, the formats
  take the logger factory and the clock of the container, and with it off
  they use their settings exactly as given; existing registrations are
  kept. `Doka.Tabular` now depends on
  `Microsoft.Extensions.DependencyInjection.Abstractions` 10.0.16.
- `NeutralizeFormulas` in `CsvExportOptions` puts a single quote before free
  text, headers included, that starts with `=`, `+`, `-`, `@`, a tab, CR, LF,
  or a full-width form of the first four, against formula injection in
  spreadsheet programs; numbers, dates, and other formatted values stay
  unchanged. The same option in `CsvImportOptions` removes that quote again.
  Both are off by default and reachable through `TabularExportOptions.Csv`
  and `TabularImportOptions.Csv`.
- `TabularBatchDestination.For` creates an import destination of the core
  package from an `ITabularBatchWriter<T>` or a function over a batch, for
  typed and row maps and for workbook sheets. The writer receives the valid
  records in batches of `TabularBatchOptions.BatchSize` while the input is
  read, is completed or abandoned per the strategy like an EF Core target, and
  can reject single rows with an own error code or report an uncertain batch.
- `DelimiterCandidates` in the CSV import options detects the delimiter from
  a list such as `;`, `,` and tab: the header record, or the first 20 records
  without a header, must split into the same number of fields for exactly
  one candidate; a file without any candidate uses the first one, and an
  ambiguous or inconsistent file is `tabular.schema.formatMismatch`.
  `ImportReport<T>.CsvDelimiter` names the delimiter a CSV import used.
- `IncludeRejectedRecordLocations` in the CSV, Excel, workbook, and common
  import options lists the record and row number of every record rejected
  because of its own data errors or by the write target, an EF Core target or
  a batch writer, in `ImportReport<T>.RejectedRecordLocations`, also when
  `MaxErrorDetails` limits the error details. The list holds coordinates only
  and stays empty by default.
- `FileTimeZoneFrom(ColumnKey)` on `DateTime`, `DateTime?`, `DateTimeOffset`,
  and `DateTimeOffset?` columns takes the time zone of each row from a string
  column of the same map, as an IANA or Windows ID, on import and export; an
  empty zone falls back to `FileTimeZone`, and an ID the system does not know
  is the new error code `tabular.conversion.unknownTimeZone`.
- `Doka.Tabular` and `Doka.Tabular.EntityFrameworkCore` carry a package icon:
  the table in the Doka orbit, with a code badge for the EF Core package.

### Changed

- An import into a write target no longer holds the rows of a table in memory.
  A partial import without source key passes each row to the target while it
  reads the file, and the target commits its groups as it goes; a strict import
  or one with a source key first checks every record and the keys, keeping only
  key values and row coordinates, then reads the input a second time and writes.
  Report, errors, and rejected locations stay the same. A forward-only input of
  such a strict or keyed import is now copied to the import buffer, which may
  spill; with `AllowSpill = false` or a `MaxTemporaryBytes` budget the table is
  read into memory as before. In a partial import without source key, a failed
  or canceled read keeps the groups committed before it.
- The dependency floors rise to the December 2026 servicing release:
  `Doka.Tabular` needs `Microsoft.Extensions.Logging.Abstractions` 10.0.16
  instead of 10.0.15, and `Doka.Tabular.EntityFrameworkCore` needs
  `Microsoft.EntityFrameworkCore.Relational` 10.0.16 instead of 10.0.15.
- The repository builds with the .NET SDK 11.0.101; the `net10.0` tests and
  samples run on the .NET 10 runtime.
- A text field reads an Excel Boolean cell as the text `TRUE` or `FALSE`, in
  every culture, like the text of a number cell, instead of rejecting it with
  `tabular.conversion.unsupportedValue`.

### Fixed

- A call without `Translations` follows `MissingTranslation` for every
  translation key of the map, as the translation guide documents: header keys,
  header prefix keys, enum and flags keys, Boolean keys, and
  `EmptyTranslationKey` are `tabular.translation.missing` by default, and
  `MissingTranslationBehavior.UseFixedText` writes the fixed texts. Before,
  such a call wrote the fixed texts silently, also a native Boolean cell in
  Excel, and 0 of a flags enum without a zero member was
  `tabular.conversion.missingRepresentation`. Calls that relied on the fixed
  texts without a dictionary set `UseFixedText`.
- `Doka.Tabular.EntityFrameworkCore`: a context is reserved for one import
  call at a time as an instance. A second call on a context that a running
  call uses now fails with `tabular.configuration.invalid` before writing,
  also through another `TabularDatabase.ForContext` description of the same
  context or a factory that hands out that context; before, it could join the
  running transaction and have its rows committed by the other call.
- `new TabularConfigurationException(errors)` with an empty list throws
  `ArgumentException` for `errors`, as documented, instead of
  `ArgumentOutOfRangeException`.
- Enum values outside the declared members are rejected instead of acting as
  some member: the `MidpointRounding` of `Rounding` and
  `SignificantDigitsRounding`, `ResolveAmbiguousTime`, `TextStyle`, and
  `ExcelDuration` throw `ArgumentOutOfRangeException` for the argument; before,
  `Rounding(1, (MidpointRounding)99)` rounded 1.25 to 1.2. An undefined
  `Strategy`, `Binding`, `MissingTranslation`, `ExpectedVariant`, Excel layout
  setting (`Mode`, `TableStyle`, `Filter`, `FreezeHeader`, alignments),
  import log `DuplicateBehavior`, or write `IsolationLevel` fails the call with
  `tabular.configuration.invalid` before the first read or write; before, it
  was ignored, reported as a format mismatch, or wrote an invalid workbook.
- An ISO 8601 date cell (`t="d"`) without a zone before the first date of the
  workbook's date system is the row error `tabular.conversion.outOfRange`,
  like the same instant with a zone, instead of failing the whole import with
  `tabular.parsing.invalidSyntax`.
- A workbook sheet with an `EndRow` after the last worksheet row (1048576) is
  a configuration error of the sheet, like `EndRow` of a single-sheet import.
  A `StartRow` after the last worksheet row is now a configuration error in
  both, also without `EndRow`.

## [1.0.0] - 2026-11-28

### Added

- `Doka.Tabular.EntityFrameworkCore`: `TabularDatabase.ForFactory` also takes a function `Func<CancellationToken, Task<TContext>>`, like `TabularJournal.ForFactory`.

### Changed

- `Doka.Tabular.EntityFrameworkCore`: `TabularJournalSettings.IgnoreScopeCase` and `TabularJournalTables.IgnoreScopeCase` are renamed to `IgnoreImportScopeCase`, because the setting applies to import scopes only.
- Both packages link the documentation site https://doka-labs.github.io/Doka.Tabular/ as their project website on nuget.org instead of the repository.

## [1.0.0-rc.1] - 2026-11-26

### Added

- `Doka.Tabular`: typed CSV and Excel import and export with immutable maps per record type, nested maps, row maps, composed values, exact conversions, enums, flags, date and time rules, and translations of headers and values.
- `Doka.Tabular`: `CsvFormat` reads and writes RFC 4180 CSV with explicit dialect options; `ExcelFormat` reads XLSX Transitional, XLSX Strict and XLSM and writes XLSX Transitional, also with several sheets per workbook.
- `Doka.Tabular`: `TabularImport` and `TabularExport` choose the format per call and check the content against it.
- `Doka.Tabular`: every call returns a report with status, counters and errors with stable codes from `TabularErrorCodes`, under a strict or a partial strategy.
- `Doka.Tabular`: buffered and streamed exports, resource limits per call, temporary files that the library removes, log events and an `ActivitySource` per call.
- `Doka.Tabular.EntityFrameworkCore`: insert, upsert and lookup targets for EF Core with savepoints per row, commit groups, several targets per row and exports from queries.
- `Doka.Tabular.EntityFrameworkCore`: import journals that detect a file imported twice and recover uncertain imports from their commit evidence, and export journals for stored files with retention.

[Unreleased]: https://github.com/doka-labs/Doka.Tabular/compare/v1.2.0...HEAD
[1.2.0]: https://github.com/doka-labs/Doka.Tabular/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/doka-labs/Doka.Tabular/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/doka-labs/Doka.Tabular/compare/v1.0.0-rc.1...v1.0.0
[1.0.0-rc.1]: https://github.com/doka-labs/Doka.Tabular/releases/tag/v1.0.0-rc.1
