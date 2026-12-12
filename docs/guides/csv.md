# CSV

## Dialect

The structure follows RFC 4180: comma, CRLF between records, and quotes around
fields that contain the delimiter, CR, LF, or a quote. Field content is any
Unicode text and is read and written unchanged.

| Option | Default | Effect |
| --- | --- | --- |
| `Delimiter` | `,` | Delimiter for header and fields |
| `DelimiterCandidates` | none | Import only: the delimiter is detected from these candidates |
| `Encoding` | UTF-8 | Invalid bytes and unrepresentable characters are encoding errors |
| `WriteBom` | `false` | Writes `EF BB BF` before UTF-8 content |
| `AllowLineBreaksInFields` | `true` | `false`: every line break ends the record |
| `RequireCrLf` | `false` | `true`: a single LF between records is a syntax error |
| `EmptyLinesAsRecords` | `false` | `true`: an empty line is a record with one empty field |

A BOM at the start of a UTF-8 file is removed on import. Windows-1252 needs an
`Encoding` instance from `CodePagesEncodingProvider`, provided by the
application.

### Delimiter detection

`DelimiterCandidates` lets an import choose the delimiter by the content, for
example `[';', ',', '\t']` for files from different spreadsheet programs:

```csharp
var report = await csv.ImportAsync(
    stream,
    map,
    new CsvImportOptions { DelimiterCandidates = [';', ',', '\t'] },
    cancellationToken);
var used = report.CsvDelimiter;
```

- With a header (`ByHeaderName`, `ByIndexWithHeader`) the header record
  decides; with `ByIndex` the first 20 records, or fewer in a shorter file.
- Each candidate reads these records with the quoting rules, so a candidate
  inside quotes does not count. A candidate fits when it splits every record
  into the same number of fields, more than one; a record its quoting rejects
  does not count for it, and the read reports that record as usual.
- Exactly one fitting candidate is used. When no candidate occurs at all, as
  in a single-column file, the first candidate is used.
- Several fitting candidates, or none while a candidate occurs, end the
  import with `tabular.schema.formatMismatch` before the first record; the
  message lists the candidates. The import never guesses.
- A candidate that joins a line into a field beyond `MaxFieldCharacters` is
  ruled out; when no candidate fits, the limit error is reported.
- The list names at least one candidate; the candidates are distinct and
  are neither a quote, CR, nor LF. Setting
  `Delimiter` and `DelimiterCandidates` in the same options is
  `tabular.configuration.invalid`; one of them set per call replaces the
  other from the format instance. The common entry point takes the
  candidates from `TabularImportOptions.Csv`.
- Detection reads the start of the input once per candidate. A forward-only
  stream, or a stream not at its start, is therefore read once into the
  import buffer within `ImportBufferBytes`, `AllowSpill`, and `MaxInputBytes`.
  A strict or keyed import into a write target, which reads the input twice,
  detects once in the first pass and reads the second with that delimiter.
- `ImportReport<T>.CsvDelimiter` names the delimiter the records were read
  with, also a set or default one. Exports always use `Delimiter`.

## Formula neutralization

A spreadsheet program can run a CSV field that starts with `=`, `+`, `-`,
`@`, a tab, a carriage return, or a line feed as a formula, and in some
locales also the full-width forms U+FF1D, U+FF0B, U+FF0D, and U+FF20. With
`NeutralizeFormulas = true` on `CsvExportOptions`, the export puts a single
quote before such free text:

| Written as free text | Never changed |
| --- | --- |
| Headers | Numbers, also negative ones and enums with `ExportAsNumber()` |
| Values of `string`, `char`, and `Rune` fields, also through a custom conversion to these types | Dates, times, and durations |
| Enum names and labels, Boolean labels from `TrueText`, `FalseText`, or translation keys | `Guid`, `BigInteger`, and the standard `true` and `false` |
| Null texts from `NullText` or `EmptyTranslationKey` | Empty fields |

The quote is part of the written data. Text that already starts with quotes
before a formula start gets one more quote, so `'=1` is written as `''=1`.
With `NeutralizeFormulas = true` on `CsvImportOptions`, the import removes
exactly one leading quote from every field, headers included, when the rest
of the field starts with a formula start, also behind further quotes; it
does so before trimming, null texts, and header binding. Export and import
with the option round-trip every value exactly. Without the option on import,
the quote stays part of the value; a number field then rejects it.

Both options are off by default, follow the usual precedence of call value
over format default, and are reachable through the common entry points as
`TabularExportOptions.Csv` and `TabularImportOptions.Csv`. Excel exports are
not affected: they write text as text cells, which a spreadsheet program
never runs as a formula. See
[D-030](../decisions/D-030-formula-neutralization-in-csv-fields.md) and the
[security design](../security/security-design.md#formula-injection-in-exported-files)
for the remaining risk.

## Header modes

| `Binding` | First row |
| --- | --- |
| `ByIndex` (default) | A record |
| `ByIndexWithHeader` | A header, ignored for binding |
| `ByHeaderName` | A header, columns are found by their headers |

Exports write a header only with `WriteHeader = true`.

## Records and width

Every record must reach the highest mapped index; additional fields are
allowed. A short record is `tabular.schema.missingColumn` for that record. An
unclosed quote with line breaks allowed ends the run with a parser error; with
`AllowLineBreaksInFields = false` only that record is rejected.

## Rejected records

With `IncludeRejectedRecordLocations`, the `RowNumber` of a listed record is
the line where the record starts. A record that spans several lines keeps
this start line, while the error of one of its fields can name a later line;
see [Errors and reports](errors-and-reports.md#rejected-records). The entries
of `IncludeItemLocations` name the start line of a returned record the same
way; see [item locations](errors-and-reports.md#item-locations).

## Format check

A CSV import whose first bytes are a ZIP or CFB container signature ends with
`tabular.schema.formatMismatch` before the first record.
