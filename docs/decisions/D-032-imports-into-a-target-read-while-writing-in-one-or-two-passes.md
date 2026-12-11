---
id: D-032
status: implemented
date: 2026-12-10
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "How an import into a write target reads its tables without holding their rows, and which guarantees the passes keep"
supersedes: []
superseded-by: []
amends: []
amended-by: []
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-032 -- Imports into a target read while writing, in one or two passes

## Context and Problem Statement

Every import read the whole table into a list of valid rows before the first
write, also with a write target such as an EF Core destination. The memory of
an import therefore grew with the number of rows: a million rows into a
database held a million records and their row coordinates until the last
commit. Two rules needed the whole table before a write:
[D-011](D-011-validation-and-pre-checks.md) rejects every occurrence of a
repeated source key, also the ones before the repetition, and a strict import
writes nothing when any row is invalid
([D-024](D-024-ef-core-transactions-and-row-error-mapping.md)). The input
itself is already buffered within the limits of the call when a second read is
needed ([D-016](D-016-resource-contract-streams-and-temporary-files.md)). An
import without target returns its records in the report and holds them by
contract. The question is how an import into a target can keep its memory
independent of the number of rows without changing the report, the errors, the
rejected locations, the counters, the transaction rules, or the journal.

## Decision Drivers

- The memory of an import into a target does not grow with the rows of a
  table.
- Report, errors and their order, `RejectedRecordLocations`, counters, status,
  transaction rules, and journal behavior stay as they were.
- A forward-only input is never read twice from the original stream, and the
  copy a second read needs adds no limit error that the import did not have.
- One reading pipeline for every path, so that a check and a write cannot
  convert a record differently.

## Considered Options

- Write while reading, after a check pass where the rules need the whole table
- Keep reading every table into memory before writing
- Write while reading in every case and undo rows that later turn out invalid

## Decision Outcome

Chosen option: "Write while reading, after a check pass where the rules need
the whole table", because it keeps every rule and every report unchanged while
the memory of the rows disappears; the second pass reads the copy that the
resource contract already makes for second reads.

### Consequences

- Good, because a partial import without source key reads the file once and
  passes each valid row to the target, which commits its groups as it goes;
  no table is held in memory.
- Good, because a strict import and an import with a source key keep the
  typed key values and two numbers per valid row instead of the records; the
  rows reach the target only after the check, so a strict import still writes
  nothing when any row is invalid, and a repeated key still rejects every
  occurrence.
- Good, because the first pass produces the errors, counters, and rejected
  locations exactly as reading into memory did; the target adds its errors
  after them as before.
- Bad, because converters and rules run once in the first pass and once more
  for every released record in the second; rules with side effects see a
  released record twice.
- Bad, because in a partial import without source key a failed or canceled
  read now keeps the groups committed before it, as a parser abort and a
  cancellation while writing already did; before, such a failure stopped the
  call before the first write. The counters of a canceled call stop where the
  cancellation was seen.
- Bad, because a forward-only input of a strict or keyed import is copied into
  the import buffer and may spill to a temporary file. Where the copy could hit
  a limit, `AllowSpill = false` or a `MaxTemporaryBytes` budget, the import
  reads the table into memory as before.
- Neutral, because `ReturnItems` of an EF Core target holds the written items,
  as an import without target holds its records, because the report returns
  them.

### Confirmation

- Performed 2026-12-10: `StreamingImportTests` show the order of reading and
  writing through a map rule and a target that log each step, for CSV and
  Excel: a partial import without key writes each row before the next is read;
  a partial import with key and a strict import read every record before the
  first write; a strict import with an invalid row reads each record once and
  calls no target; duplicates and invalid records are not converted in the
  second pass.
- Performed 2026-12-10: `StreamingImportTests.Equivalence` runs ten scenarios
  (partial and strict, with and without key, one error detail, parser abort,
  broken record, a target that ends the table early) through the earlier path,
  a forward-only input whose copy may not spill and that is read into memory,
  and through the new path: status, completeness, counters, every error with
  record, row and related locations, rejected locations, written rows, and the
  end of reading are equal. The same scenarios without target give the same
  reading result; removing the read of the rest of a table after the target
  ended made the `partial-target-ends` case fail.
- Performed 2026-12-10: `StreamingImportTests.Failures` cover an input that
  fails while the target writes (failed table, `tabular.io.failed`, rows before
  the failure passed) against one that ends normally, a cancellation while the
  target writes, and an error that only the second pass of a strict import
  finds (the table is failed) against one without.
- Performed 2026-12-10: `StreamingImportTests.Workbooks` cover a partial
  workbook, a strict workbook with transactions per sheet, a strict workbook
  with one transaction that checks every sheet before the first write, an
  invalid second sheet that writes no sheet, a second pass that finds a new
  error in the last sheet and abandons every sheet, and the expansion budget: the
  smallest `MaxExpandedBytes` with which the workbook imports without target is
  enough for both passes, one byte less is `tabular.resource.limitExceeded`
  without writing.
- Performed 2026-12-10: `StreamingWriteTests` import into SQLite and count the
  stored users from a second connection while the map checks each row: with
  group size 2 the counts are 0, 0, 2, 2, 4 for five rows; a strict import sees
  no stored user in either pass; an input failing after four rows with group
  size 3 keeps three users, one ending normally keeps five.
- Performed 2026-12-10: the solution builds with warnings as errors and all
  suites pass: 8505 tests, 8492 passed, 13 skipped as before (server-only
  cases on SQLite and engine-specific cases).
- Performed 2026-12-10: `StorageBenchmarks` with the short job
  (`--filter '*StorageBenchmarks*' --job short`, .NET 10.0.16, Apple
  silicon), before and after the change, with the new `Strategy` parameter and
  the new profile `ef-csv-large` (1,000,000 rows). Allocated stays the same,
  because every row is still converted and written: 1.83 GB for
  `ef-csv-medium`, 1.89 to 1.96 GB for `ef-xlsx-medium`, 18.26 to 18.42 GB for
  `ef-csv-large`. The collections that show surviving rows drop: for
  `ef-csv-large` strict, Gen1 from 31,000 to 3,000 and Gen2 from 4,000 to 0
  per 1,000 operations; partial Gen1 from 32,000 to 4,000 and Gen2 from 4,000
  to 0; Gen2 is 0 for every profile after the change. The times are
  diagnostic: strict imports take longer because of the second pass (large
  21.8 s and 26.8 s), partial medium imports took 6.2 s and 3.2 s.
- Performed 2026-12-10: the peak of the managed heap above the generated input,
  sampled every 2 ms around one `ProfileRun.ImportIntoAsync` into a new SQLite
  database, before and after: `ef-csv-medium` strict 94.2 MB and 13.5 MB,
  partial 94.3 MB and 12.2 MB; `ef-csv-large` strict 498.3 MB and 23.6 MB,
  partial 492.3 MB and 12.2 MB. The maximum resident set size of the process
  for `ef-csv-large` fell from 630 MB (strict) and 613 MB (partial) to 251 MB,
  the size of the process that only generates the input. A partial import keeps
  the same peak for 100,000 and 1,000,000 rows; the remaining growth of a strict
  import is the open transaction of the target, which keeps eight bytes per
  written row until its single commit.

## Pros and Cons of the Options

### Write while reading, after a check pass where the rules need the whole table

- Good, because memory no longer depends on the rows of a table, and every
  rule of D-011 and D-024 keeps its meaning.
- Good, because the first pass and the read into memory share the same reader
  and the same duplicate check, so their errors cannot differ.
- Bad, because strict and keyed imports read and convert the input twice.

### Keep reading every table into memory before writing

- Good, because each record is converted once and the input is read once.
- Bad, because the memory of an import into a database grows with the file;
  large files need more memory than the database write itself.

### Write while reading in every case and undo rows that later turn out invalid

- Good, because the input is read once.
- Bad, because a duplicate found after a committed group would need that group
  undone, which contradicts confirmed groups of D-024 and cannot be done in an
  application transaction.
- Bad, because a strict import would hold its transaction open over rows that
  are already known to be rolled back, and the report would show writes that
  never stay.

## More Information

An import into a target reads each table in one of two ways. A partial import
without source key, neither from the call nor from a match of the target,
reads the table once; the target takes each valid row as it is read. When the
target ends the table early, for example after a failed commit, the rest of the
table is read without writing, so that errors and counters cover the whole
table; the errors of the target follow the errors of reading. An exception of
the input ends the rows as a parser abort does, the target discards its open
group, and the exception then ends the call as before.

A strict import or an import with a source key reads the table twice. The first
pass reads, converts, and validates every record with the errors and counters
of the table and stages the key values of each valid row; it keeps the numbers
of the rejected records. The duplicate check then runs key by key over the
staged values exactly as over the rows before. When the check releases rows,
the second pass opens the input from its start, skips the rejected records
without converting them, and passes the other valid rows to the target. A
record the second pass rejects although the first accepted it, possible only
with rules that are not deterministic, is reported; in a strict import the
target then commits nothing.

The second pass reads a path or a seekable stream at position 0 again, and the
buffered copy that an Excel workbook or an import journal needs anyway. Any
other stream is copied into the import buffer when `AllowSpill` is `true` and
no `MaxTemporaryBytes` is set, so that the copy cannot add a limit error. With
`AllowSpill = false` or a temporary-file budget the table is read into memory
before writing, as before; this is the case in which the rules prevent
streaming.

A workbook follows the same rules per sheet. A partial import writes each sheet
while it is read; a strict import with `TransactionPerSheet` checks each sheet
before writing it; a strict import with one shared transaction checks every
sheet before the first write and then writes all sheets in the second pass, so
a sheet with errors still writes no sheet. A sheet read twice in one package
counts once against `MaxExpandedBytes`, because the second read unpacks the
same bytes that the first counted. An import without target is unchanged.

### Re-evaluation Triggers

- Applications need converters or rules that run exactly once per record.
- Applications need strict or keyed imports of forward-only inputs with
  `AllowSpill = false` or a temporary-file budget without holding the rows.
- The key values of very large files exceed the memory an application can
  give a call; a check that keeps key hashes and confirms collisions in a third
  pass would then be evaluated.

### Decision History

- 2026-12-10: Decision recorded with status implemented.

### Implementation References

- [TableReader.cs](../../src/Doka.Tabular/Import/TableReader.cs),
  [TableStream.cs](../../src/Doka.Tabular/Import/TableStream.cs),
  [SourceKeyCheck.cs](../../src/Doka.Tabular/Import/SourceKeyCheck.cs), and
  [ImportEngine.cs](../../src/Doka.Tabular/Import/ImportEngine.cs)
- [IImportRowFeed.cs](../../src/Doka.Tabular/Import/IImportRowFeed.cs),
  [ImportRowFeed.cs](../../src/Doka.Tabular/Import/ImportRowFeed.cs), and
  [ListRowFeed.cs](../../src/Doka.Tabular/Import/ListRowFeed.cs)
- [ImportRun.Writing.cs](../../src/Doka.Tabular/Import/ImportRun.Writing.cs)
- [WorkbookImportRun.Writing.cs](../../src/Doka.Tabular/Excel/WorkbookImportRun.Writing.cs),
  [WorkbookImportSheet{T}.Run.cs](../../src/Doka.Tabular/Excel/WorkbookImportSheet%7BT%7D.Run.cs), and
  [ExcelSheetSource.cs](../../src/Doka.Tabular/Excel/ExcelSheetSource.cs)
- [RowWorkFeed.cs](../../src/Doka.Tabular.EntityFrameworkCore/Writing/RowWorkFeed.cs)
  and [WriteSession.Rows.cs](../../src/Doka.Tabular.EntityFrameworkCore/Writing/WriteSession.Rows.cs)
- [StreamingImportTests.cs](../../tests/Doka.Tabular.Tests/StreamingImportTests.cs)
  with its partials and
  [StreamingWriteTests.cs](../../tests/Doka.Tabular.EntityFrameworkCore.Tests/StreamingWriteTests.cs)
- [StorageBenchmarks.cs](../../benchmarks/Doka.Tabular.Benchmarks/StorageBenchmarks.cs)

### Sources

- No external sources; repository evidence only.
