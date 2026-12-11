---
id: D-018
status: implemented
date: 2026-12-11
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "The CSV syntax, dialect rules, and field content"
supersedes: []
superseded-by: []
amends: []
amended-by: []
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-018 -- CSV dialect and content

## Context and Problem Statement

RFC 4180 defines the structure of CSV but limits field text to printable
ASCII. Real files contain umlauts, tabs, and control characters, use
semicolons, and end lines with LF. Some files use line breaks in quoted
fields, others never do. Applications that receive files from several
sources do not always know whether a file uses semicolons, commas, or tabs.

## Decision Drivers

- The RFC structure is binding.
- Content is kept exactly.
- Deviations from the RFC are named rules.
- The delimiter is never guessed: it is set, or detected unambiguously from
  named candidates, or the import fails.

## Considered Options

- RFC 4180 structure with named dialect rules
- Strict RFC 4180 only

## Decision Outcome

Chosen option: "RFC 4180 structure with named dialect rules", because it keeps
the RFC structure and handles real files explicitly.

### Consequences

- Good, because the writer writes CRLF, quotes as needed, and writes no BOM
  unless requested.
- Good, because invalid bytes and characters the encoding cannot represent are
  encoding errors, never silent replacements.
- Bad, because the last record has no trailing line break; readers must accept
  both forms as the RFC allows.
- Good, because `DelimiterCandidates` lets one import accept files with
  different delimiters, and `ImportReport<T>.CsvDelimiter` shows which one was
  used.
- Bad, because detection reads the start of the input once per candidate, so a
  forward-only input with candidates is buffered within the import limits.

### Confirmation

- Performed 2026-11-17: the CSV syntax and encoding tests cover field content,
  quoting, semicolons, single-column empties, record boundaries, unclosed
  quotes in both line-break modes, empty lines, column selection, minimum
  width, encodings, and BOM.
- Performed 2026-12-10: the delimiter detection tests cover semicolon, comma,
  and tab files, a single-column and an empty file taking the first candidate,
  ambiguous files and headers as `tabular.schema.formatMismatch`, a candidate
  inside quotes, different field counts, the header record versus the first 20
  records (the 21st record does not decide, a different 20th fails), the
  exclusion of `Delimiter` in the same options and the replacement per call,
  quote, CR, LF, repeated and empty candidates, forward-only and offset
  streams, the import buffer without spill, `MaxInputBytes`,
  `MaxFieldCharacters`, an encoding error, a byte order mark, a broken record,
  the common entry point, and Excel and workbook reports without a delimiter.
- Performed 2026-12-11: `DelimiterDetectionTwoPassTests` imports a strict and
  a keyed CSV file with candidates into a write target, which reads the input
  twice per
  [D-032](D-032-imports-into-a-target-read-while-writing-in-one-or-two-passes.md):
  the report names the detected delimiter, the target receives every record,
  and a counting input shows that the second pass reads the file exactly once
  more than a single pass; detecting again in the second pass turned the test
  red.

## Pros and Cons of the Options

### RFC 4180 structure with named dialect rules

- Good, because quoting follows the RFC and only the delimiter, CR, LF, and
  quotes trigger it.
- Good, because `AllowLineBreaksInFields`, `RequireCrLf`,
  `EmptyLinesAsRecords`, `Delimiter`, `DelimiterCandidates`, `Encoding`, and
  `WriteBom` are explicit.
- Bad, because field content beyond printable ASCII is a deliberate extension
  of the RFC.

### Strict RFC 4180 only

- Good, because the rules are minimal.
- Bad, because common files with umlauts, semicolons, or LF would be rejected.

## More Information

An unclosed quote with line breaks allowed ends the run as parser abort;
without line breaks in fields it rejects the record and the parser continues
on the next line.

### Delimiter detection

`DelimiterCandidates` on the CSV import options names the delimiters an import
chooses from. With a header (`ByHeaderName`, `ByIndexWithHeader`) the header
record decides; with `ByIndex` the first 20 records, or fewer in a shorter
file. Each candidate reads these records with the reader and its quoting
rules, so a candidate inside quotes does not count; a record its quoting
rejects does not count for that candidate and is reported by the read. A
candidate fits when it splits every counted record into the same number of
fields above one. Exactly one fitting candidate is used. When no candidate
occurs at all, as in a single-column or empty file, the first candidate is
used. Several fitting candidates, or none while a candidate occurs, end the
import with `tabular.schema.formatMismatch` before the first record, and the
message lists the candidates. A candidate that joins a line into a field
beyond `MaxFieldCharacters` is ruled out; when no candidate fits, the limit
error is reported.

The candidates name at least one delimiter, are distinct, and are neither a
quote, CR, nor LF. `Delimiter` and `DelimiterCandidates` in the same options
are a configuration error. One of them set per call replaces the other from
the format instance, because a nullable delimiter cannot be cleared per call.
Detection needs a seekable input; a forward-only stream or a stream that is
not at its start is read once into the import buffer, with `ImportBufferBytes`,
`AllowSpill`, `MaxTemporaryBytes`, and `MaxInputBytes`. The report names the
delimiter in `ImportReport<T>.CsvDelimiter`, also a set or default one; it is
`null` for Excel and when the import ends before the records are opened.
Exports always write with `Delimiter`. A strict or keyed import into a write
target that reads the input twice detects once, in its first pass; the second
pass reads the same bytes with the detected delimiter.

A frequency heuristic that picks the most likely delimiter was not chosen,
because it decides silently on ambiguous files; requiring `Delimiter` for
every file was not chosen, because applications then need their own detection
before the import.

### Re-evaluation Triggers

- RFC 4180 is replaced by a standards-track document.
- Applications need other quote characters.
- Applications need delimiter detection beyond the header record or the first
  20 records, or files regularly fit several candidates.

### Decision History

- 2026-11-17: Decision recorded with status proposed.
- 2026-11-21: Status changed from proposed to accepted.
- 2026-11-21: Status changed from accepted to implemented.
- 2026-12-10: Amended with delimiter detection from `DelimiterCandidates` and
  the used delimiter in the import report, decided by Dominic Kalkbrenner.
- 2026-12-11: The second pass of an import into a write target reads with the
  delimiter its first pass detected.

### Implementation References

- [CsvRecordSource.cs](../../src/Doka.Tabular/Csv/CsvRecordSource.cs) and [CharReader.cs](../../src/Doka.Tabular/Csv/CharReader.cs)
- [CsvWriteSettings.cs](../../src/Doka.Tabular/Csv/CsvWriteSettings.cs), [CsvTableWriter.cs](../../src/Doka.Tabular/Csv/CsvTableWriter.cs)
- [CsvSyntaxTests.cs](../../tests/Doka.Tabular.Csv.Tests/CsvSyntaxTests.cs)
- [CsvDelimiterDetector.cs](../../src/Doka.Tabular/Csv/CsvDelimiterDetector.cs), [CsvImportFormat.cs](../../src/Doka.Tabular/Csv/CsvImportFormat.cs), [CsvFormat.cs](../../src/Doka.Tabular/Csv/CsvFormat.cs)
- [CsvDelimiterDetectionTests.cs](../../tests/Doka.Tabular.Csv.Tests/CsvDelimiterDetectionTests.cs), [CsvDelimiterDetectionTests.Configuration.cs](../../tests/Doka.Tabular.Csv.Tests/CsvDelimiterDetectionTests.Configuration.cs), [CsvDelimiterDetectionTests.Inputs.cs](../../tests/Doka.Tabular.Csv.Tests/CsvDelimiterDetectionTests.Inputs.cs)
- [DelimiterDetectionEntryPointTests.cs](../../tests/Doka.Tabular.Tests/DelimiterDetectionEntryPointTests.cs), [DelimiterDetectionTwoPassTests.cs](../../tests/Doka.Tabular.Tests/DelimiterDetectionTwoPassTests.cs), [ImportRun.Writing.cs](../../src/Doka.Tabular/Import/ImportRun.Writing.cs)

### Sources

- [RFC 4180, Common Format and MIME Type for Comma-Separated Values (CSV) Files](https://www.rfc-editor.org/rfc/rfc4180.txt) (primary source; retrieved 2026-11-17)
