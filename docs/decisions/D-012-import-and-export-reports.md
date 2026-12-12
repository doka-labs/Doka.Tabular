---
id: D-012
status: implemented
date: 2026-12-12
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "The content and status of the reports returned by every call"
supersedes: []
superseded-by: []
amends: []
amended-by: ["D-031"]
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-012 -- Import and export reports

## Context and Problem Statement

Callers need to know whether a run succeeded, how many rows were taken over,
why it ended, and what reached the target. Committed groups, pending rows in
an application transaction, and uncertain commits have to be distinguishable.
Cancellation is a normal outcome, not an error.

## Decision Drivers

- One report shape for every call.
- Counters that do not mix committed, pending, and uncertain rows.
- The cause of an abort is visible even with an error limit of zero.

## Considered Options

- Immutable reports with status, counters, and FatalError
- Exceptions for aborts and a result for data errors

## Decision Outcome

Chosen option: "Immutable reports with status, counters, and FatalError",
because it shows every outcome, including partial ones, in one place.

### Consequences

- Good, because `ImportReport<T>` carries typed `Items` and the journal
  decision.
- Good, because `ExportReport` states `PathOutput` or `StreamOutput` and the
  stored `FileId`.
- Good, because `ImportReport<T>.RejectedRecordLocations` lists the record and
  row number of every record rejected for its own data errors when the call
  sets `IncludeRejectedRecordLocations`, also beyond `MaxErrorDetails`, and,
  per [D-031](D-031-application-defined-batch-destinations.md), the rows that
  the write target rejects, the writer of a batch destination or an EF Core
  target with a row error, after the records rejected while reading.
- Good, because `ImportReport<T>.ItemLocations` lists every item of `Items`
  with the record and row number it was read from when the call sets
  `IncludeItemLocations`, as the same instances and in the same order; it is
  `null` without the option and wherever `Items` is `null`. A batch
  destination returns no items; per
  [D-031](D-031-application-defined-batch-destinations.md) its writer receives
  the same coordinates with each record through `ForLocated`.
- Bad, because applications check the status instead of catching exceptions.

### Confirmation

- Performed 2026-11-17: the behavior, stream, EF, and journal tests check
  statuses, counters, error limits, fatal errors, cancellation without errors,
  and output states.
- Performed 2026-12-10: `RejectedRecordLocationTests` and
  `ExcelRejectedRecordTests` check the rejected-record coordinates of CSV,
  Excel, and workbook imports with and without the option, and the CSV smoke
  tests check the start line of records that span several lines.
- Performed 2026-12-11: `TargetRejectedRecordTests` check that rows an EF Core
  target rejects are listed after the records rejected while reading, for CSV,
  Excel, and workbook imports into SQLite, and not listed without the option.
- Performed 2026-12-12: `ItemLocationTests`, `CsvItemLocationTests`,
  `ExcelItemLocationTests`, and `ItemLocationWriteTests` check the item
  coordinates of CSV, Excel, and workbook imports past a header, an empty line,
  a record over two lines, and a rejected record, the same instances as in
  `Items`, strict failures, source-key duplicates, batch destinations, and EF
  Core targets with and without `ReturnItems` on SQLite.

## Pros and Cons of the Options

### Immutable reports with status, counters, and FatalError

- Good, because `ReportStatus` has Succeeded, CompletedWithErrors, Failed, and
  Canceled, plus NotStarted for sheets.
- Good, because `FatalError` names the error that ended the run.
- Bad, because counters need not add up to the rows read.

### Exceptions for aborts and a result for data errors

- Good, because aborts stop the caller immediately.
- Bad, because confirmed commits before an abort would be lost from view.

## More Information

A token cancellation creates no error and no fatal error. A technical error is
never turned into Canceled afterwards.

### Re-evaluation Triggers

- Applications need per-sheet error lists.
- A new output target needs a new output state.

### Decision History

- 2026-11-17: Decision recorded with status proposed.
- 2026-11-21: Status changed from proposed to accepted.
- 2026-11-21: Status changed from accepted to implemented.
- 2026-12-10: Consequences and confirmation extended with the opt-in list of
  rejected-record coordinates in import reports.
- 2026-12-10: Amended by D-031: the list also holds the rows that the writer of
  a batch destination rejects.
- 2026-12-11: Amended by D-031: the list also holds the rows that an EF Core
  target rejects.
- 2026-12-12: Consequences and confirmation extended with the opt-in list of
  returned items with their record coordinates in import reports.

### Implementation References

- [ImportReport.cs](../../src/Doka.Tabular/Reports/ImportReport.cs)
- [ExportReport.cs](../../src/Doka.Tabular/Reports/ExportReport.cs)
- [TabularRejectedRecord.cs](../../src/Doka.Tabular/Reports/TabularRejectedRecord.cs)
- [TabularItemLocation.cs](../../src/Doka.Tabular/Reports/TabularItemLocation.cs)
- [ReportStatus.cs](../../src/Doka.Tabular/Reports/ReportStatus.cs), [PathOutputState.cs](../../src/Doka.Tabular/Reports/PathOutputState.cs), [StreamOutputState.cs](../../src/Doka.Tabular/Reports/StreamOutputState.cs), [TabularReportDiagnostics.cs](../../src/Doka.Tabular/Reports/TabularReportDiagnostics.cs), [ImportJournalDecision.cs](../../src/Doka.Tabular/Reports/ImportJournalDecision.cs), [ImportJournalResult.cs](../../src/Doka.Tabular/Reports/ImportJournalResult.cs)

### Sources

- No external sources; repository evidence only.
