# Custom destinations

## Write batches with a function

`TabularBatchDestination.For` turns an own store, such as a bulk copy, a
message queue, or a web API, into an import destination of the core package.
The function receives the valid records in batches of `BatchSize`:

```csharp
var destination = TabularBatchDestination.For<Contact>(
    (batch, cancellationToken) => store.InsertAsync(batch, cancellationToken),
    new TabularBatchOptions { BatchSize = 500 });

var report = await import.ImportAsync(stream, TabularType.Csv, map, destination,
    new TabularImportOptions { Strategy = ImportStrategy.Partial }, cancellationToken);
```

A batch counts as imported once the function returns. A function cannot take a
batch back: a batch whose function throws or is canceled counts as
`RowsUncertain`, and a strict import that fails while writing keeps the batches
written before it. Use a writer when the store can discard rows.

## Write batches with a writer

An `ITabularBatchWriter<T>` writes a batch and keeps it open until Tabular
completes or abandons it, like a transaction. It can reject single rows with an
own error code or report that it does not know what it stored:

```csharp
public sealed class ContactWriter : ITabularBatchWriter<Contact>
{
    public async Task<TabularBatchResult> WriteAsync(
        IReadOnlyList<Contact> batch,
        CancellationToken cancellationToken)
    {
        var locked = await _store.StageAsync(batch, cancellationToken);

        return TabularBatchResult.Rejected(
            [.. locked.Select(index => new TabularBatchRejection(index, ContactCodes.Locked))]);
    }

    public Task CompleteAsync() => _store.CommitAsync(CancellationToken.None);

    public Task AbandonAsync() => _store.RollbackAsync(CancellationToken.None);
}

var destination = TabularBatchDestination.For(new ContactWriter(store),
    new TabularBatchOptions { BatchSize = 500 });
```

`CompleteAsync` and `AbandonAsync` take no token: a canceled completion would
leave the stored state unknown, and abandoning is the cleanup of the run.

A row map works the same way with `ITabularBatchWriter<TabularRow>` or a
function over `IReadOnlyList<TabularRow>`; `row.Get(role)` returns the record
of a role.

## Write batches with source coordinates

`TabularBatchDestination.ForLocated` takes a writer or a function over
`TabularItemLocation<T>` instead of `T`. Each entry carries the record with
its `RecordNumber` and `RowNumber`, counted as in
[Item locations](errors-and-reports.md#item-locations), so a store can keep
where each record was read without holding the table:

```csharp
var destination = TabularBatchDestination.ForLocated<Contact>(
    (batch, cancellationToken) => store.InsertAsync(
        [.. batch.Select(entry => (entry.Item, entry.RowNumber))], cancellationToken),
    new TabularBatchOptions { BatchSize = 500 });
```

Batches, rejections by index, completion, and abandonment are the same as
with `For`; `ITabularBatchWriter<TabularItemLocation<T>>` is the writer form.

## Strategies and units

| Strategy | Batches | Completion |
| --- | --- | --- |
| `ImportStrategy.Strict` | Written only when every record of the table is valid, in a second read after the check | Once after the last batch; a rejected row or a failure abandons all batches of the table |
| `ImportStrategy.Partial` | The valid records | After every batch; a rejected row stays out, the other rows of the batch are completed |

The rules match an EF Core target whose commit group is one batch. After a
parser abort in a partial import, the full batches before it stay and the
records of the last, incomplete batch are not written.

## Reading and memory

Batches are written while the input is read, as for an EF Core target, so
the call holds at most one batch of records. A partial import without
`SourceKey` reads the table once and writes each batch as soon as it is full;
a failure or cancellation while reading keeps the batches completed before
it, and the records of the incomplete batch are not written. A strict import,
or one with a `SourceKey`, first checks every record and the keys, then reads
the input a second time and writes the released records in batches. A record
that the second read rejects although the first accepted it, possible only
with rules that are not deterministic, abandons the open batches of a strict
import. The inputs that can be read twice, and the case in which the table is
read into memory instead, are listed in
[memory of imports into a target](resources-and-limits.md#memory-of-imports-into-a-target).

## Report

| Event | Report |
| --- | --- |
| Completed batch | Rows in `RowsImported` |
| Row in `TabularBatchResult.Rejected` | Data error with the given code and the location of the record, counted in `RowsRejected` and listed in `RejectedRecordLocations` when requested |
| `TabularBatchResult.Uncertain` | Open rows in `RowsUncertain`, `FatalError` `tabular.persistence.commitUnknown`; neither completed nor abandoned |
| `WriteAsync` throws | `FatalError` `tabular.callback.failed`; the open rows are abandoned |
| A rejected position outside the batch, a position twice, or `null` | `FatalError` `tabular.callback.invalidResult`; the open rows are abandoned |
| `CompleteAsync` throws | Open rows in `RowsUncertain`, `FatalError` `tabular.persistence.commitUnknown` |
| `AbandonAsync` throws | Open rows in `RowsUncertain`; without an earlier fatal error `FatalError` is `tabular.persistence.rollbackUnknown` |
| Cancellation | Status `Canceled`; the open rows are abandoned |

`RowsSkipped` and `RowsPendingCommit` stay zero, and `Items` and
`ItemLocations` are `null`; the writer holds the records. See [Errors and reports](errors-and-reports.md) for
the general report fields.

## Workbooks

`ExcelImportBuilder.Add` takes a batch destination like an EF Core target.
Sheets that name the same writer share its open rows: a strict workbook import
checks every sheet before the first batch, writes every sheet and completes
once after the last one, and a failing sheet abandons the rows of all sheets. Set `TransactionPerSheet` to complete each
sheet on its own; all write targets of a workbook use the same setting, and a
strict workbook import over several writers without it is a configuration
error, because it cannot be atomic.

## Not supported

- An import journal: a batch destination has no import log and no duplicate
  file protection. Pass a `SourceKey` in the import options to reject repeated
  keys within a file.
- Returned records: `Items` is `null`.
