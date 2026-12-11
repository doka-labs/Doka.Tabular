---
id: D-030
status: implemented
date: 2026-12-10
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "Whether and how the CSV export protects against formula injection, and how the CSV import reads protected fields back"
supersedes: []
superseded-by: []
amends: []
amended-by: []
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-030 -- Formula neutralization in CSV fields

## Context and Problem Statement

CSV has no cell types. A spreadsheet program that opens a CSV file can run a
field as a formula when it starts with `=`, `+`, `-`, `@`, a tab, a carriage
return, or a line feed, and in some locales also with the full-width forms
U+FF1D, U+FF0B, U+FF0D, and U+FF20 ([OWASP CSV Injection][owasp]). Until now
the CSV writer wrote every field unchanged, as
[D-018](D-018-csv-dialect-and-content.md) requires, and left neutralization
to the application. Excel exports already write text as text cells, never as
formulas ([D-020](D-020-excel-export-layout-and-cell-types.md)).

The question is whether the library offers a protection for CSV exports, which
fields it applies to, and how an import of such a file gets the original
values back.

## Decision Drivers

- Text from users or translations in a CSV export must not run as a formula
  when the application asks for protection.
- Numbers, dates, and other formatted values keep their exact text; a
  negative number must not become text.
- An export and an import with the same setting round-trip every value
  exactly; without the setting nothing changes, so existing files and
  consumers keep working.
- The format is chosen at run time: a CSV-only setting lives in the CSV
  options and is reachable through the common entry points.

## Considered Options

- Opt-in single-quote prefix on free text with matching removal on import
- Opt-in tab prefix inside the quoted field
- Leave neutralization to the application

## Decision Outcome

Chosen option: "Opt-in single-quote prefix on free text with matching removal
on import", because it is the mitigation OWASP names, it leaves formatted
values untouched, and the matching import rule makes the round trip exact.

- `CsvExportOptions.NeutralizeFormulas` (`bool?`, default `false`) puts one
  single quote before free text that starts with a formula start. Free text
  is a header, the value of a `string`, `char`, or `Rune` field (also through
  a custom conversion to these types), an enum name or label, a Boolean label
  from `TrueText`, `FalseText`, or translation keys, and a null text. Numbers
  (also enums with `ExportAsNumber()`), dates, times, durations, `Guid`,
  `BigInteger`, and the standard `true` and `false` are formatted values and
  never change.
- Text that starts with quotes before a formula start is free text that needs
  a prefix too: `'=1` is written as `''=1`.
- `CsvImportOptions.NeutralizeFormulas` (`bool?`, default `false`) removes
  exactly one leading quote from every field, headers included, when the rest
  of the field starts with a formula start, also behind further quotes. The
  removal happens in the record reader, before trimming, null texts, and
  header binding see the field.
- Both options merge like the other CSV options: call value, then format
  default, then `false`. The common entry points pass them on through
  `TabularExportOptions.Csv` and `TabularImportOptions.Csv`.

### Consequences

- Good, because an application protects a CSV export with one setting, and
  headers, labels, and translated texts are covered as well as values.
- Good, because a negative number or duration stays a number for every
  consumer; only text that a person or a translation supplied gets the quote.
- Good, because export and import with the option round-trip every value,
  including values that already start with quotes.
- Bad, because the quote is part of the written data: consumers that do not
  remove it see it, and an import without the option keeps it, so a number
  field rejects a quoted null text such as `'-`.
- Bad, because a spreadsheet program can lose the protection when a user
  saves and reopens the file, as OWASP warns; the option reduces the risk but
  does not remove it.
- Neutral, because the import removes the quote from every field, not only
  from text fields; a formatted value of an export never starts with a quote,
  so the round trip is not affected.

### Confirmation

- Performed 2026-12-10: the tests in
  [FormulaNeutralizationTests.cs](../../tests/Doka.Tabular.Tests/FormulaNeutralizationTests.cs)
  export each formula start, the full-width forms included, with and without
  the option; free text without a formula start stays unchanged; own quotes
  before a formula start get one more quote; a prefixed field with a delimiter
  keeps the prefix inside the quotes; `-5`, `-2.5`, `-3`, `-01:00:00`, and an
  enum number stay unchanged while the text `-5` in a string field gets the
  prefix; characters, runes, enum and Boolean labels, a null text of a number
  field, and a header get the prefix, and the header stays unchanged without
  the option.
- Performed 2026-12-10: the tests in
  [FormulaNeutralizationTests.Import.cs](../../tests/Doka.Tabular.Tests/FormulaNeutralizationTests.Import.cs)
  remove the prefix of each formula start, keep it without the option and
  before other text, remove exactly one of several quotes, bind a prefixed
  header by name only with the option, and round-trip text values and a null
  text through export and import. A property test checks with random text that
  the import removes a quote exactly when the export added one.
- Performed 2026-12-10: the tests in
  [FormulaNeutralizationTests.Options.cs](../../tests/Doka.Tabular.Tests/FormulaNeutralizationTests.Options.cs)
  confirm that a format default applies to a call without the value and that
  a call value of `false` wins over it, for export and import, that the common
  entry points pass the inner CSV value on, and that an Excel export through
  the common entry point keeps `=1` as an unchanged text cell.
- Performed 2026-12-10: with the free-text check of the writer and the option
  check of the reader replaced by `true`, the tests for signed numbers, for
  the string and number field with the same text, and for the import without
  the option fail.

## Pros and Cons of the Options

### Opt-in single-quote prefix on free text with matching removal on import

- Good, because OWASP names the single quote as the prefix that makes a
  spreadsheet program read the field as text.
- Good, because the import option removes exactly the added quote, so the
  library reads its own protected files without loss.
- Bad, because the quote stays visible in the data for every other consumer.

### Opt-in tab prefix inside the quoted field

- Good, because OWASP reports it as the variant that survives saving and
  reopening in Microsoft Excel.
- Bad, because the tab is invisible in the data and changes downstream
  processing, which OWASP names as its trade-off; a tab is itself a formula
  start in the OWASP list, so the import rule could not tell an added tab from
  a value that starts with one.
- Bad, because a field that only a tab protects must be quoted, which changes
  the quoting rules of [D-018](D-018-csv-dialect-and-content.md).

### Leave neutralization to the application

- Good, because the writer stays a plain RFC 4180 writer without a setting.
- Bad, because every application has to find headers, labels, and translated
  texts itself, which the library resolves internally, and has to write its
  own import rule to read the files back.

## More Information

The check of a field looks at the first character after leading quotes. The
export adds a quote when that character is a formula start; the import
removes one quote when the field starts with a quote and the same check holds
for the rest. Both directions use the same character set, so a value the
export left unchanged is never shortened by the import.

The writer decides per cell: converters mark the text they write as free text
or as formatted text, and the CSV writer adds the prefix only to free text.
Excel writers ignore the mark.

### Re-evaluation Triggers

- OWASP or a spreadsheet vendor publishes another set of formula starts or
  another recommended prefix.
- An application needs the protection to survive saving and reopening in a
  spreadsheet program.
- An application needs the protection for formatted values with custom
  formats that can start with a formula start.

### Decision History

- 2026-12-10: Decision recorded with status implemented.

### Implementation References

- [FormulaNeutralization.cs](../../src/Doka.Tabular/Csv/FormulaNeutralization.cs)
- [CsvTableWriter.cs](../../src/Doka.Tabular/Csv/CsvTableWriter.cs) and
  [CsvRecordSource.cs](../../src/Doka.Tabular/Csv/CsvRecordSource.cs)
- [CsvExportOptions.cs](../../src/Doka.Tabular/Csv/CsvExportOptions.cs),
  [CsvImportOptions.cs](../../src/Doka.Tabular/Csv/CsvImportOptions.cs), and
  [CsvFormat.cs](../../src/Doka.Tabular/Csv/CsvFormat.cs)
- [OutputCell.cs](../../src/Doka.Tabular/Conversion/OutputCell.cs) and
  [ValueConverter{T}.cs](../../src/Doka.Tabular/Conversion/ValueConverter%7BT%7D.cs)
- [FormulaNeutralizationTests.cs](../../tests/Doka.Tabular.Tests/FormulaNeutralizationTests.cs)

### Sources

- [OWASP CSV Injection][owasp] (primary source; retrieved 2026-12-10). The
  page lists the formula starts including the full-width forms, recommends a
  single quote before the field, warns that Microsoft Excel can lose such
  escaping after saving and reopening, describes a tab prefix inside the
  quoted field with its trade-off, and states that no universal strategy is
  safe for all spreadsheet programs and consumers.

[owasp]: https://community.owasp.org/attacks/CSV_Injection
