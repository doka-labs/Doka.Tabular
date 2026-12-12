# Resources and limits

Limits are set in the format options and apply per call.

| Option | Default | Effect |
| --- | --- | --- |
| `ImportBufferBytes` | 16 MiB | Input kept in memory, then a temporary file |
| `OutputBufferBytes` | 16 MiB | Buffered exports and stored files |
| `AllowSpill` | `true` | `false` forbids temporary files for buffers |
| `TemporaryDirectory` | system temporary directory | Location of own temporary files |
| `MaxTemporaryBytes` | none | Sum of concurrent temporary files of a call |
| `MaxInputBytes` | none | Bytes read from the input |
| `MaxFieldCharacters` | none | UTF-16 code units per field, also unmapped |
| `MaxExpandedBytes` (Excel) | 1 GiB | Bytes unpacked from a workbook |

A reached limit is the technical error `tabular.resource.limitExceeded`.

## Streams and paths

Passed streams stay open; paths are opened and closed by the library. Inputs
may be forward-only; when a second read is needed, the input is buffered within
the limits above. Exports into a path write a temporary file next to the target
and publish it with an atomic rename; a failure leaves an existing file
unchanged. Exports into a stream write while the source is read;
`StreamOutput` tells whether the output is complete or partial.

Own temporary files are removed on success, failure, and cancellation. A
buffered file handed to the caller is removed when its stream is disposed.

## Memory of imports into a target

An import into a write target does not hold the rows of a table. A partial
import without source key reads the table once and passes each valid row to
the target as it is read; an EF Core target commits its groups and a
[batch destination](custom-destinations.md#reading-and-memory) completes its
batches as it goes, so a failure or cancellation while reading keeps the groups
committed before it, like a parser abort. A strict import, or one with a source key, first reads and
checks every record and the keys, then reads the input a second time and
passes the released rows; the first pass keeps the typed key values and two
numbers per valid row, and the numbers of the rejected records. Errors, counters
and rejected locations are the same as when the table is read into memory.

| Input of a strict or keyed import | Second pass reads |
| --- | --- |
| Path, or seekable stream at position 0 | the input again |
| Excel workbook, or import with journal | the buffered copy that the call makes anyway |
| Other stream, `AllowSpill = true` and no `MaxTemporaryBytes` | a copy in the import buffer, spilled when larger |
| Other stream otherwise | nothing: the table is read into memory, so the copy cannot add a limit error |

Converters and rules run once per record in the first pass and once more for
each released record in the second. A workbook sheet that is read twice counts
once against `MaxExpandedBytes`. An import without target still returns its
records in the report and holds them; `ReturnItems` of an EF Core target holds
the written items for the same reason. `IncludeItemLocations` adds one entry
with the item and two numbers per returned item.

Measured with the benchmark profiles on SQLite, the managed heap of a partial
import of 1,000,000 CSV rows into EF Core grows by about 12 MB, the same as for
100,000 rows; reading the table into memory first needed about 490 MB.
