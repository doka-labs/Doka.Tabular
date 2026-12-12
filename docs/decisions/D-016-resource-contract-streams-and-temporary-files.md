---
id: D-016
status: implemented
date: 2026-12-12
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "Buffers, limits, temporary files, and stream ownership"
supersedes: []
superseded-by: []
amends: []
amended-by: []
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-016 -- Resource contract, streams and temporary files

## Context and Problem Statement

Inputs come from forward-only streams such as SFTP, and processing sometimes
needs to read again, for hashes, duplicate overviews, or ZIP directories.
Unbounded buffering exhausts memory; ZIP bombs expand without bound.
Applications need predictable limits and cleanup.

## Decision Drivers

- Memory use of buffers is bounded and configurable.
- Every own temporary file is removed on success, failure, and cancellation.
- Limits are exact and reported as technical errors.

## Considered Options

- Configured buffers with spill and per-call limits
- Load everything into memory

## Decision Outcome

Chosen option: "Configured buffers with spill and per-call limits", because it
bounds stored data and cleans up in every case.

### Consequences

- Good, because passed streams stay open and paths are opened and closed by
  the library.
- Good, because path exports publish atomically by rename and leave the
  previous file on failure.
- Good, because a spilled buffer is created with mode `0600` on Linux and
  macOS, encrypted with AES-GCM in 64 KiB chunks under a key held only in
  memory, and opened with `DeleteOnClose`, so other local users cannot read it
  and a file left after a crash holds no readable content.
- Good, because a call can forbid spilling and lower `MaxTemporaryBytes` in its
  options, but never allow or raise what the format instance sets.
- Bad, because ZIP entry streams flush synchronously on dispose, so the Excel
  writer buffers archive output and passes it on asynchronously.

### Confirmation

- Performed 2026-11-17: the stream and resource tests check stream ownership,
  atomic publication, cancellation before publication, partial output, spill
  and handover, limits at and one above the boundary, and negative limits.
- Performed 2026-11-17: an Excel and a CSV export into a target that rejects
  synchronous writes receive bytes while the source still delivers.
- Performed 2026-12-12: `ProtectedFileStreamTests` check that the stored
  bytes hold no plain content, reads at any position, a changed byte failing
  the read, the mode `0600` on Unix, and the deletion when the file closes;
  `CallResourceLimitTests`, `CsvSpillPerCallTests`, and `ExcelSpillPerCallTests`
  check the precedence of call and format, equal results of strict and keyed
  imports with and without spilling, a quoted line break, a fatal syntax error,
  cancellation in the second pass, and spilled exports.

## Pros and Cons of the Options

### Configured buffers with spill and per-call limits

- Good, because import and output buffers of 16 MiB spill to own temporary
  files when allowed.
- Good, because `MaxInputBytes`, `MaxFieldCharacters`, `MaxTemporaryBytes`,
  and `MaxExpandedBytes` (1 GiB) are checked while reading.
- Bad, because DTOs themselves are not bounded.

### Load everything into memory

- Good, because the code is simpler.
- Bad, because large and hostile inputs exhaust memory.

## More Information

A file handed over to the caller leaves the call's cleanup and is deleted when
its stream is disposed. Cleanup failures are reported as own technical errors
without local paths.

### Re-evaluation Triggers

- Applications need a process-wide budget.
- The BCL ZIP writer gains asynchronous entry disposal.

### Decision History

- 2026-11-17: Decision recorded with status proposed.
- 2026-11-21: Status changed from proposed to accepted.
- 2026-11-21: Status changed from accepted to implemented.
- 2026-12-12: Consequences and confirmation extended with protected spill
  files and the spill settings of a call, after a consumer reported readable
  raw data in spilled import buffers.

### Implementation References

- [ResourceLimits.cs](../../src/Doka.Tabular/Resources/ResourceLimits.cs)
- [ProtectedFileStream.cs](../../src/Doka.Tabular/Resources/ProtectedFileStream.cs) and [TemporaryFiles.cs](../../src/Doka.Tabular/Resources/TemporaryFiles.cs)
- [SpillBuffer.cs](../../src/Doka.Tabular/Resources/SpillBuffer.cs), [PreparedInput.cs](../../src/Doka.Tabular/Resources/PreparedInput.cs), and [CountingReadStream.cs](../../src/Doka.Tabular/Resources/CountingReadStream.cs)
- [ExcelWorkbookWriter.cs](../../src/Doka.Tabular/Excel/ExcelWorkbookWriter.cs) and [AsyncDrainStream.cs](../../src/Doka.Tabular/Excel/AsyncDrainStream.cs)
- [CsvStreamAndResourceTests.cs](../../tests/Doka.Tabular.Csv.Tests/CsvStreamAndResourceTests.cs)

### Sources

- No external sources; repository evidence only.
