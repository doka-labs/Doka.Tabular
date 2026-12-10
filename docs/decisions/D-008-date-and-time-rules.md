---
id: D-008
status: implemented
date: 2026-12-10
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "Reading and writing DateOnly, TimeOnly, DateTime, DateTimeOffset, and TimeSpan in text and Excel cells"
supersedes: []
superseded-by: []
amends: []
amended-by: []
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-008 -- Date and time rules

## Context and Problem Statement

Time values appear as ISO texts, culture texts, and Excel serial numbers in
two date systems. Local times without offset are ambiguous across daylight
saving changes. Excel serial numbers are doubles that cannot hold every tick.
Journal times and expiry rules need a controllable clock for tests.

## Decision Drivers

- No silent shift of time values.
- Results do not depend on the time zone of the machine.
- Excel values read back unchanged after export.
- Time-dependent rules are testable without waiting.

## Considered Options

- Explicit zones and exact values with coarsest read-back
- Machine time zone and nearest tick

## Decision Outcome

Chosen option: "Explicit zones and exact values with coarsest read-back",
because it keeps results independent of the machine and makes Excel round
trips exact.

### Consequences

- Good, because two-digit years are rejected at `.Build()`.
- Good, because `TimeProvider` in the format and journal options controls
  every time the library takes.
- Good, because `FileTimeZoneFrom` takes the zone of each row from a string
  column of the same map and applies the gap, overlap, rounding, offset, and
  `ExcelAsUtc` rules of `FileTimeZone` unchanged in both directions; an empty
  zone falls back to `FileTimeZone`.
- Bad, because a zone ID is resolved by the system: IANA and Windows IDs
  convert into each other only through ICU, so an ID can be known on one
  machine and `tabular.conversion.unknownTimeZone` on another.
- Bad, because a culture date text must reproduce exactly with the short date
  pattern of the culture.

### Confirmation

- Performed 2026-11-17: the time tests cover culture and ISO texts, offsets,
  file zones, daylight saving gaps and overlaps, kinds, rounding, both date
  systems, serial numbers without date format, offsets in Excel, durations,
  and sub-millisecond values.
- Performed 2026-12-10: `TimeZoneColumnTests` and `ExcelTimeZoneColumnTests`
  check zone columns with IANA and Windows IDs in CSV, Excel, and workbook
  sheets, the zone column before and after the time column, an empty zone with
  and without `FileTimeZone`, unknown IDs in every row, a failing zone cell
  without a second error, gaps with and without `ShiftInvalidTime`, overlaps
  with both resolutions, texts with an offset also with an empty or unknown
  zone, the released zone ID, native cells with and without
  `ExcelAsUtc`, export and round trips, export failures, a column selection
  without the zone column, a nested map, a custom conversion, and the
  `Build()` rejections of a missing key, a non-string column, the time column
  itself, a direction mismatch, and a composed part.

## Pros and Cons of the Options

### Explicit zones and exact values with coarsest read-back

- Good, because `FileTimeZone`, `ResolveAmbiguousTime`, and `ShiftInvalidTime`
  make every local time explicit.
- Good, because a native serial of a point in time or time of day is read back
  as the coarsest tick value that gives the same double, so written values
  survive; durations use the nearest tick, which their small values already
  read back exactly.
- Bad, because values below the resolution of a serial need text or rounding.

### Machine time zone and nearest tick

- Good, because it needs no configuration.
- Bad, because results differ between machines and normal times do not
  round-trip through Excel.

## More Information

A zone column is another column of the same map that is imported and exported
wherever its time column is; parts of composed values and columns of other
maps cannot name a zone, so a nested map keeps its pairs under any key prefix.
The import reads zone columns before the other members of a record and
resolves the zone only where a local time without offset needs it, as with
`FileTimeZone`: texts with an offset, native cells of an `ExcelAsUtc` column,
and empty time cells need no zone. Each call resolves an ID once with
`TimeZoneInfo.TryFindSystemTimeZoneById`, also when it is unknown, and keeps
one copy of the field settings per zone. The message of
`tabular.conversion.unknownTimeZone` names no ID; the ID is the source value
of the error when the zone column has `IncludeSourceValue()`.

The export always writes the 1900 date system. Durations are written in days
by default or in a unit chosen with `ExcelDuration`; a negative duration in
the default format is an export error.

### Re-evaluation Triggers

- Excel changes the precision of serial numbers.
- Applications need other default zone handling.
- .NET changes how `TimeZoneInfo.FindSystemTimeZoneById` resolves IANA and
  Windows IDs.

### Decision History

- 2026-11-17: Decision recorded with status proposed.
- 2026-11-21: Status changed from proposed to accepted.
- 2026-11-21: Status changed from accepted to implemented.
- 2026-12-10: Consequences, confirmation, and more information extended with
  the time zone of each row from a zone column (`FileTimeZoneFrom`).

### Implementation References

- [TimeConverterBase.cs](../../src/Doka.Tabular/Conversion/TimeConverterBase.cs)
- [TimestampConverterBase.cs](../../src/Doka.Tabular/Conversion/TimestampConverterBase.cs)
- [DateOnlyConverter.cs](../../src/Doka.Tabular/Conversion/DateOnlyConverter.cs), [TimeOnlyConverter.cs](../../src/Doka.Tabular/Conversion/TimeOnlyConverter.cs), [DateTimeConverter.cs](../../src/Doka.Tabular/Conversion/DateTimeConverter.cs), [DateTimeOffsetConverter.cs](../../src/Doka.Tabular/Conversion/DateTimeOffsetConverter.cs), [TimeSpanConverter.cs](../../src/Doka.Tabular/Conversion/TimeSpanConverter.cs)
- [TimeText.cs](../../src/Doka.Tabular/Conversion/TimeText.cs)
- [ExcelDates.cs](../../src/Doka.Tabular/Conversion/ExcelDates.cs)
- [TimeTests.cs](../../tests/Doka.Tabular.Tests/TimeTests.cs)
- [RowTimeZone.cs](../../src/Doka.Tabular/Conversion/RowTimeZone.cs), [ConversionContext.cs](../../src/Doka.Tabular/Conversion/ConversionContext.cs)
- [MapStructureValidator.cs](../../src/Doka.Tabular/Mapping/MapStructureValidator.cs), [NodePlan.cs](../../src/Doka.Tabular/Import/NodePlan.cs), [ExportPlan.TimeZones.cs](../../src/Doka.Tabular/Export/ExportPlan.TimeZones.cs)
- [TimeZoneColumnTests.cs](../../tests/Doka.Tabular.Tests/TimeZoneColumnTests.cs) and its topic partials `TimeZoneColumnTests.*.cs`, [ExcelTimeZoneColumnTests.cs](../../tests/Doka.Tabular.Excel.Tests/ExcelTimeZoneColumnTests.cs)

### Sources

- [TimeZoneInfo.FindSystemTimeZoneById(String) Method](https://learn.microsoft.com/en-us/dotnet/api/system.timezoneinfo.findsystemtimezonebyid) (primary source; retrieved 2026-12-10)
  states that Windows also accepts IANA IDs since .NET 6, but not with NLS or
  in the globalization-invariant mode, and that Linux and macOS use ICU.
- [Date, Time, and Time Zone Enhancements in .NET 6](https://devblogs.microsoft.com/dotnet/date-time-and-time-zone-enhancements-in-net-6/) (primary source; retrieved 2026-12-10)
  states that `FindSystemTimeZoneById` converts an ID to the other form
  through ICU when the system does not have it.
