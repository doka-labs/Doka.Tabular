---
id: D-031
status: implemented
date: 2026-12-12
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "How an application writes imported records into its own store through the core package"
supersedes: []
superseded-by: []
amends: ["D-012"]
amended-by: []
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-031 -- Application-defined batch destinations

## Context and Problem Statement

`TabularImportDestination<T>` could only be created by the EF Core package.
An application that stores records elsewhere, for example through a bulk
copy, a message queue, or a web API, took `Items` from the report and wrote
them itself. It then lost what an import with a destination provides: the
strict and partial rules applied to the write, rejected rows with codes and
locations in the report, honest counters for uncertain outcomes, cancellation,
and workbook sheets that write together. The core package needs a public way
to define such a destination without exposing its internal sink contract.

## Decision Drivers

- The strategy means the same for every destination: strict writes nothing
  when a record is invalid, partial writes the valid records, and a failure
  while writing is reported like an EF Core target.
- The report stays honest: rows whose storage is unknown count as uncertain,
  never as imported or discarded.
- The public surface stays small, typed, and free of journal or EF concepts.
- Existing EF Core destinations, overloads, and type names keep working.

## Considered Options

- Batch writer interface with a delegate overload in the core package
- Public sink interface mirroring the internal sink contract
- Records in the report, written by the application

## Decision Outcome

Chosen option: "Batch writer interface with a delegate overload in the core
package", because it gives own stores the strategy, report, and workbook rules
of a destination with three small members and keeps the internal sink contract
free to change.

### Consequences

- Good, because `TabularBatchDestination.For(writer, options)` and
  `TabularBatchDestination.For(write, options)` return a
  `TabularImportDestination<T>` that every import entry point and
  `ExcelImportBuilder.Add` already accept, for typed maps and, with
  `TabularRow`, for row maps.
- Good, because `ITabularBatchWriter<T>` completes or abandons its open rows
  like a transaction: after every batch in a partial import, once per table in
  a strict one, and once per workbook in a strict workbook import without
  `TransactionPerSheet`.
- Good, because `TabularBatchDestination.ForLocated(writer, options)` and
  `TabularBatchDestination.ForLocated(write, options)` pass each record as a
  `TabularItemLocation<T>` with its record and row number, so a store that
  streams the records still knows where each one was read; the batches,
  rejections by index, and completion rules are the same as with `For`.
- Good, because a writer can reject single rows with own codes; they become
  data errors with locations, count in `RowsRejected`, and appear in
  `RejectedRecordLocations` when requested.
- Good, because the batches are written while the input is read, as for an
  EF Core target per
  [D-032](D-032-imports-into-a-target-read-while-writing-in-one-or-two-passes.md):
  a partial import without source key reads once and writes each full batch,
  a strict or keyed import checks the table first and writes in a second pass,
  so the call holds at most one batch of records.
- Bad, because the delegate form cannot take a batch back: a strict import
  that fails while writing keeps the earlier batches, and a failed batch counts
  as uncertain.
- Neutral, because it amends
  [D-012](D-012-import-and-export-reports.md): rows that the write target
  rejects, a batch writer or an EF Core target with a row error, are listed in
  `RejectedRecordLocations` after the records rejected while reading.
- Bad, because a batch destination has no import journal, so duplicate files
  are not detected and uncertain outcomes are clarified by the application.

### Confirmation

- Performed 2026-12-10: `BatchDestinationTests` (with the partials
  `Strategies`, `Failures`, and `Workbooks`) passes for CSV, Excel, and
  workbook imports. It checks batch sizes 1, 2, 3, and 10; a batch size below
  1 as a configuration error without writing; the delegate and the interface
  form and the forwarded token; completion per strategy; a strict import with
  an invalid record that writes nothing and a partial one that writes the
  valid records; rows the writer rejects in partial and strict imports, their
  codes, locations, and `RejectedRecordLocations` with and without the option;
  an uncertain batch, a failing completion, a throwing writer, a failing
  abandonment, invalid results, and cancellation in both strategies; a parser
  abort that keeps only full batches; row maps; and workbooks with one writer,
  with a rejection or a failing completion in the last sheet, with
  `TransactionPerSheet`, with two writers with and without it, with mixed
  settings, and with a failing delegate.
- Performed 2026-12-11: `BatchDestinationTests.Streaming` shows for CSV and
  Excel through a map rule and a function destination that log each step: a
  partial import writes each batch of two before the next rows are read, a
  strict import reads every record before the first batch and writes in the
  second pass, and a cancellation while reading keeps the batches written
  before it. The earlier tests pass unchanged on the streaming sink.
- Performed 2026-12-11: `TargetRejectedRecordTests` import into SQLite and
  check that rows an EF Core target rejects are listed after the records
  rejected while reading, for partial and strict CSV, Excel, and a workbook
  sheet, and that nothing is listed without the option.
- Performed 2026-12-12: `BatchDestinationTests.Locations` checks for CSV and
  Excel that a located writer and a located function receive each record with
  its record and row number in batches of 1, 2, and 10, past an invalid
  record in a partial import, nothing in a strict import with an invalid
  record, a writer rejection by index with the same coordinates in the error
  and in `RejectedRecordLocations`, the abandonment of a strict import, the
  coordinates per sheet of a workbook, and null arguments.
  `CsvItemLocationTests` checks the start lines past a header, an empty line,
  a record over two lines, and a rejected record.
- Performed 2026-12-10: deliberate violations in the sink (no listed writer
  rejections, no trimming after a read abort, completion of every strict
  table, no open count for a failed batch, no tentative rows of earlier
  sheets, completion after every strict batch) each turn at least one of these
  tests red.

## Pros and Cons of the Options

### Batch writer interface with a delegate overload in the core package

- Good, because the writer sees only batches, completion, and abandonment;
  journal, preparation, and transaction groups stay internal.
- Good, because the same rules for uncertain commits and unconfirmed rollbacks
  apply as for EF Core targets, with the existing error codes.
- Bad, because a writer must keep rows open until completion to give a strict
  import its all-or-nothing meaning.

### Public sink interface mirroring the internal sink contract

- Good, because an application could also supply source keys, a journal gate,
  and own transaction groups.
- Bad, because the contract would freeze internal details such as journal
  steps and report data, and every writer would implement members it does not
  need.

### Records in the report, written by the application

- Good, because nothing new is needed in the library.
- Bad, because the application rebuilds batching, strategy, rejected rows,
  uncertain counting, and workbook atomicity itself, and the report does not
  show what reached the store.

## More Information

The factory is named `TabularBatchDestination` because the EF Core package
already has `TabularDestination` in its own namespace; a second type of that
name would make both ambiguous for applications that import both namespaces.
`CompleteAsync` and `AbandonAsync` take no `CancellationToken`: completing
started work and taking it back are cleanup that a canceled call must not
skip, as EF Core commits and rollbacks run with `CancellationToken.None`.

The run maps the answers of the writer to existing codes: an exception of
`WriteAsync` is `tabular.callback.failed`, a result that names a position
outside the batch, a position twice, or `null` is
`tabular.callback.invalidResult`, `TabularBatchResult.Uncertain` and a failing
`CompleteAsync` are `tabular.persistence.commitUnknown`, and a failing
`AbandonAsync` is `tabular.persistence.rollbackUnknown`. After a parser abort
or a failed read in a partial import, only full batches are written, like the
confirmed commit groups of an EF Core target; a second pass of a strict import
that finds a new error abandons the open batches. Sheets that name the same writer share its open
rows within one call; a strict workbook import over several writers without
`TransactionPerSheet` is a configuration error, as for several databases; the
message names write targets that do not share one transaction. The
contract for applications is described in the
[custom destinations guide](../guides/custom-destinations.md).

### Re-evaluation Triggers

- Applications need an import journal or duplicate-file protection for their
  own stores.
- Applications need records returned in `Items` or source keys supplied by the
  destination.

### Decision History

- 2026-12-10: Decision recorded with status implemented.
- 2026-12-11: Batches are written while the input is read, in one or two
  passes per D-032.
- 2026-12-11: Rows that an EF Core target rejects are listed in
  `RejectedRecordLocations` as well, and the configuration error for several
  write targets of a strict workbook names no database.
- 2026-12-12: `ForLocated` passes each record with its source coordinates to
  the writer or function.

### Implementation References

- [ITabularBatchWriter.cs](../../src/Doka.Tabular/Import/ITabularBatchWriter.cs), [TabularBatchDestination.cs](../../src/Doka.Tabular/Import/TabularBatchDestination.cs), [TabularBatchOptions.cs](../../src/Doka.Tabular/Import/TabularBatchOptions.cs), [TabularBatchResult.cs](../../src/Doka.Tabular/Import/TabularBatchResult.cs), [TabularBatchRejection.cs](../../src/Doka.Tabular/Import/TabularBatchRejection.cs)
- [BatchSink.cs](../../src/Doka.Tabular/Import/BatchSink.cs), [BatchSink.Write.cs](../../src/Doka.Tabular/Import/BatchSink.Write.cs), [BatchSink.Units.cs](../../src/Doka.Tabular/Import/BatchSink.Units.cs), [BatchSession.cs](../../src/Doka.Tabular/Import/BatchSession.cs), [BatchDestination.cs](../../src/Doka.Tabular/Import/BatchDestination.cs)
- [BatchDestinationTests.cs](../../tests/Doka.Tabular.Tests/BatchDestinationTests.cs), [BatchDestinationTests.Strategies.cs](../../tests/Doka.Tabular.Tests/BatchDestinationTests.Strategies.cs), [BatchDestinationTests.Failures.cs](../../tests/Doka.Tabular.Tests/BatchDestinationTests.Failures.cs), [BatchDestinationTests.Workbooks.cs](../../tests/Doka.Tabular.Tests/BatchDestinationTests.Workbooks.cs), [BatchDestinationTests.Streaming.cs](../../tests/Doka.Tabular.Tests/BatchDestinationTests.Streaming.cs), [BatchDestinationTests.Locations.cs](../../tests/Doka.Tabular.Tests/BatchDestinationTests.Locations.cs)
- [WriteSession.Rows.cs](../../src/Doka.Tabular.EntityFrameworkCore/Writing/WriteSession.Rows.cs), [WriteSink.cs](../../src/Doka.Tabular.EntityFrameworkCore/Writing/WriteSink.cs), [TargetRejectedRecordTests.cs](../../tests/Doka.Tabular.EntityFrameworkCore.Tests/TargetRejectedRecordTests.cs)

### Sources

- No external sources; repository evidence only.
