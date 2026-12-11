---
id: D-034
status: implemented
date: 2026-12-11
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "Which .NET and EF Core majors the 1.x packages support after the release of .NET 11"
supersedes: []
superseded-by: []
amends: []
amended-by: []
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-034 -- Target net10.0 and net11.0 in one release line

## Context and Problem Statement

Both packages targeted only `net10.0`, and `Doka.Tabular.EntityFrameworkCore`
depended on EF Core 10. .NET 11 and EF Core 11 were released on 2026-11-10 as
a standard-term release; .NET 10 is the long-term release of 2025-11-11. Both
are supported until 2028-11-14 ([support policy][support-policy]). An
application on EF Core 11 runs on .NET 11, because EF Core 11 "will not run
on earlier .NET versions" ([EF Core 11 news][ef11-news]), and cannot use an EF
Core package built against EF Core 10. Applications that stay on .NET 10 keep
needing fixes. The question is how the `1.x` packages serve both groups.

## Decision Drivers

- Applications on .NET 10 and on .NET 11 receive the same fixes and features
  for as long as Microsoft supports both.
- The package version follows the public API of Doka.Tabular, not the
  platform ([VERSIONING.md](../../VERSIONING.md)); the release policy records
  the coupling as `independent`.
- The public API is the same on every supported platform, so an application
  can change its framework without changing its code.
- Every supported framework is built, tested on every database engine, and
  validated against the last stable package in CI and in the release.
- Shared source with as few framework-specific branches as possible.

## Considered Options

- Multi-target net10.0 and net11.0 in one release line
- Stay on net10.0 only
- Separate release lines with a new major for .NET 11

## Decision Outcome

Chosen option: "Multi-target net10.0 and net11.0 in one release line", because
it serves applications on both supported frameworks with one version and one
public API, keeps the package version independent of the platform, and needs
no framework-specific code in the packages.

`Directory.Build.props` sets `TargetFrameworks` to `net10.0;net11.0` for every
project. `Directory.Packages.props` gives each package released with .NET one
version per framework, under the condition
`'$(TargetFramework)' == 'netN.0'` that the release line check of
`doka-labs/workflows` accepts: EF Core and Microsoft.Extensions 10.0.16 and
11.0.1, Npgsql 10.0.4 and 11.0.0, `Doka.EntityFrameworkCore.MySql` 10.7.1 and
11.0.1, `Microsoft.Extensions.TimeProvider.Testing` 10.11.1 and 11.1.0. Other
packages keep one version. The repository builds with SDK 11.0.101; the
language version follows each framework (C# 14 for `net10.0`, C# 15 for
`net11.0`), so shared code uses the language of `net10.0`.

### Consequences

- Good, because one `1.x` package carries `lib/net10.0` and `lib/net11.0`; an
  application gets the assembly and the dependency floors of its framework,
  EF Core 10.0.16 on .NET 10 and EF Core 11.0.1 on .NET 11.
- Good, because the public API files are shared by both frameworks; the
  analyzers check each build against the same `PublicAPI.Shipped.txt`.
- Good, because package validation compares both frameworks with each other
  and with the `net10.0` assets of the baseline 1.0.0, so a break on either
  framework fails the pack.
- Good, because `Doka.Tabular` has no package dependency on .NET 11: its shared
  framework contains `Microsoft.Extensions.DependencyInjection.Abstractions`
  and `Microsoft.Extensions.Logging.Abstractions`, and the pack leaves the
  `net11.0` dependency group empty.
- Bad, because every test job runs twice, once per framework, which doubles
  the CI time of the test matrix.
- Bad, because the `net10.0` jobs need the .NET 10 runtime next to the SDK of
  `global.json`, which CI installs with SDK 10.0.405.
- Bad, because shared code cannot use C# 15 or .NET 11 APIs without a
  framework branch, and a branch that changes the public API is excluded by
  the drivers.
- Neutral, because the benchmarks move to BenchmarkDotNet 0.16.0-preview.2,
  the first version that runs .NET 11 processes, as in the other Doka
  repositories.

### Confirmation

Checks performed on 2026-12-11 with SDK 11.0.101:

- `dotnet restore Doka.Tabular.slnx` writes a `net10.0` and a `net11.0`
  section into each of the 20 lock files; the `net10.0` sections differ from
  the previous ones only by the BenchmarkDotNet graph of the two benchmark
  projects.
- `python3 -m tools.release_lines check --root <checkout> --line
  refs/heads/main --pull-request` of `doka-labs/workflows` v0.10.0 reports
  `targetFrameworks` `net10.0`, `net11.0` and 20 lock files. A
  Microsoft.Extensions package of major 10 in a `net11.0` section fails the
  check; before the pins for coverlet.MTP it failed with
  `Microsoft.Extensions.Configuration 10.0.14 does not fit net11.0`.
- `dotnet build Doka.Tabular.slnx -c Release` ends with 0 warnings and 0
  errors for 40 outputs, every project for both frameworks.
- `dotnet test --solution Doka.Tabular.slnx -c Release --no-build` passes for
  both frameworks, including the PostgreSQL and MariaDB tests through
  Testcontainers: 8,772 passed and 13 skipped on `net10.0`, 8,774 passed and
  13 skipped on `net11.0`; the two more are the complex-type cases below.
- The coverage gate of `doka-labs/workflows` v0.10.0
  (`tools/coverage/coverage.py`) merges the 14 Cobertura reports of the seven
  measured test projects on both frameworks and passes: `Doka.Tabular` 98.86 %
  lines and 94.51 % branches, `Doka.Tabular.EntityFrameworkCore` 99.47 % and
  93.68 %, every critical class found under its name.
- `dotnet pack` of both packages runs package validation without findings
  against the baseline 1.0.0; the nuspec of `Doka.Tabular.EntityFrameworkCore`
  has a `net10.0` group with `Microsoft.EntityFrameworkCore.Relational`
  10.0.16 and a `net11.0` group with 11.0.1, both with `Doka.Tabular` of the
  same version.
- `ComplexMemberKeyTests` fails on `net11.0` without the entity-type check of
  the match coverage and passes with it. The export format cases `X` for
  `Half` and `float` and `x4` for `double?` fail on `net11.0` without the hex
  specifier check and pass on both frameworks with it.

Planned: every pull request and release runs the test workflows
`.github/workflows/tests-unit.yml`, `tests-mysql.yml` and `tests-postgres.yml`
once per framework; each job uploads its TRX results and coverage report
under a name with the framework.

## Pros and Cons of the Options

### Multi-target net10.0 and net11.0 in one release line

- Good, because applications on .NET 10 and .NET 11 get the same version and
  the same fixes until 2028-11-14.
- Good, because the version stays independent of the platform, as
  `VERSIONING.md` and the release policy state.
- Good, because the code needs one adaptation for EF Core 11, which compiles
  for both frameworks.
- Bad, because the CI test matrix doubles.
- Bad, because the lock files and `Directory.Packages.props` carry a version
  per framework for each package released with .NET.

### Stay on net10.0 only

- Good, because nothing changes in the build, the CI, or the dependencies.
- Bad, because `Doka.Tabular.EntityFrameworkCore` cannot run with EF Core 11,
  so applications on .NET 11 lose the EF Core package.
- Bad, because the core package runs on .NET 11 only through roll-forward and
  is never tested there.

### Separate release lines with a new major for .NET 11

- Good, because each line has one framework and one EF Core major, like the
  coupled provider repositories.
- Bad, because a major version that only changes the platform contradicts
  `VERSIONING.md`, where a major changes the public API incompatibly.
- Bad, because every fix is released twice, once per line, for as long as
  both frameworks are supported.

## More Information

EF Core 11 lets keys and indexes use properties nested in a complex type
([EF Core 11 news][ef11-news]), and the members of an index are now typed as
`IPropertyBase`, against which the code for EF Core 10 did not compile. The
check whether the pairs of a match form a unique key compared only the names
of the key or index members. It now takes `IReadOnlyPropertyBase` and counts a
key or index only when all its members belong to an entity type, so a unique
index on a complex-type property with the name of a paired entity property
does not cover the match. The same code compiles for both frameworks; the
cases that need such an index run only on `net11.0`, because EF Core 10
cannot configure it.

.NET 11 formats `Half`, `float` and `double` in hexadecimal with the
specifier `X` ([.NET 11 library news][net11-libraries]), which .NET 10 rejects.
A map with that export format would build on `net11.0`, but the number parser
of a culture does not read the text back, so every export would fail with a
precision loss. The specifier stays an invalid export format of binary floating
point fields on both frameworks, as it was in 1.0.0.

.NET 11 converts `double` to `decimal` correctly rounded instead of to 15
significant digits ([breaking change][net11-decimal]), so `(decimal)-0.0015` is
`-0.0015000000000000000312250226`. Test cases that meant a decimal literal now
parse it from text. The conversions from `decimal` and `BigInteger` to `double`
are correctly rounded as well; they feed the exactness checks of Excel numbers,
which compare with the exact decimal value and pass on both frameworks.

With the analyzers of SDK 11, CA2016 asks the samples to pass their token to
`TextWriter.WriteLineAsync` on `net11.0`; the samples write their output
through the `ReadOnlyMemory<char>` overload with the token, which both
frameworks have.

`coverlet.MTP` 10.1.1 depends on `Microsoft.Extensions.Configuration` and
`Microsoft.Extensions.Configuration.Json` 10.0.14. The release policy requires
every Microsoft.Extensions package of a `net11.0` graph to belong to major 11,
so `Directory.Packages.props` pins both to 11.0.1 for `net11.0`; with
transitive pinning in the test projects they lift the configuration packages
of the coverage collector.

The PostgreSQL tests run on PostgreSQL 15, 16, 17, 18, and 19 on both
frameworks and name the major of their server with `SetPostgresVersion`.
Npgsql 11 assumes PostgreSQL 16, so an application with EF Core 11 on
PostgreSQL 15 names version 15 the same way.

### Re-evaluation Triggers

- .NET 12 is released (November 2027): a further framework joins the line or
  replaces one.
- .NET 10 or .NET 11 reaches its end of support on 2028-11-14, or Microsoft
  changes that date.
- A feature needs an API that only one framework has and would change the
  public API of one target.
- A provider or EF Core release no longer offers a version of one of the two
  majors that fits the other dependencies.

### Decision History

- 2026-12-11: Decision recorded with status implemented.

### Implementation References

- [Directory.Build.props](../../Directory.Build.props), [Directory.Packages.props](../../Directory.Packages.props), [global.json](../../global.json), [release-policy.json](../../.github/release-policy.json)
- [tests-unit.yml](../../.github/workflows/tests-unit.yml), [tests-mysql.yml](../../.github/workflows/tests-mysql.yml), [tests-postgres.yml](../../.github/workflows/tests-postgres.yml), [run-tests action](../../.github/actions/run-tests/action.yml)
- [TargetDefinition.cs](../../src/Doka.Tabular.EntityFrameworkCore/Writing/TargetDefinition.cs), [ComplexMemberKeyTests.cs](../../tests/Doka.Tabular.EntityFrameworkCore.Tests/ComplexMemberKeyTests.cs)
- [NumberRules.cs](../../src/Doka.Tabular/Conversion/NumberRules.cs), [ConversionTests.ExportFormats.cs](../../tests/Doka.Tabular.Tests/ConversionTests.ExportFormats.cs), [ConversionTests.NumberStyles.cs](../../tests/Doka.Tabular.Tests/ConversionTests.NumberStyles.cs)
- [BenchmarkStructureTests.cs](../../tests/Doka.Tabular.Benchmarks.Tests/BenchmarkStructureTests.cs)
- [support-and-qualification.md](../support-and-qualification.md)

### Sources

- [.NET and .NET Core Support Policy][support-policy] (primary source; retrieved 2026-12-11). Lists .NET 11 as STS released 2026-11-10 and .NET 10 as LTS released 2025-11-11, both with end of support on 2028-11-14 and latest patches 11.0.1 and 10.0.16.
- [What's New in EF Core 11][ef11-news] (primary source; retrieved 2026-12-11). States that EF Core 11 requires the .NET 11 runtime and describes keys and indexes on properties of complex types.
- [What's new in .NET libraries for .NET 11][net11-libraries] (primary source; retrieved 2026-12-11). Describes hexadecimal formatting and parsing of `double`, `float` and `Half`.
- [Decimal and BigInteger floating-point conversions are correctly rounded][net11-decimal] (primary source; retrieved 2026-12-11). States that conversions from `double` to `decimal` no longer keep only 15 significant digits.

[support-policy]: https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core
[ef11-news]: https://learn.microsoft.com/ef/core/what-is-new/ef-core-11.0/whatsnew
[net11-libraries]: https://learn.microsoft.com/dotnet/core/whats-new/dotnet-11/libraries
[net11-decimal]: https://learn.microsoft.com/dotnet/core/compatibility/core-libraries/11/decimal-biginteger-floating-point-conversions
