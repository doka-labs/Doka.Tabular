# Support and qualification

## Product baseline

Both packages target `net10.0` and `net11.0` (`Directory.Build.props`),
[D-034](decisions/D-034-target-net10.0-and-net11.0-in-one-release-line.md).
Their direct dependencies per framework, with the lowest version NuGet
resolves and no upper bound:

| Package | Framework | Dependency | Version range |
| --- | --- | --- | --- |
| `Doka.Tabular` | `net10.0` | `Microsoft.Extensions.DependencyInjection.Abstractions` | `>= 10.0.16` |
| `Doka.Tabular` | `net10.0` | `Microsoft.Extensions.Logging.Abstractions` | `>= 10.0.16` |
| `Doka.Tabular` | `net11.0` | none; the shared framework of .NET 11 contains both abstractions | - |
| `Doka.Tabular.EntityFrameworkCore` | both | `Doka.Tabular` | exactly the version of the same release |
| `Doka.Tabular.EntityFrameworkCore` | `net10.0` | `Microsoft.EntityFrameworkCore.Relational` | `>= 10.0.16` |
| `Doka.Tabular.EntityFrameworkCore` | `net11.0` | `Microsoft.EntityFrameworkCore.Relational` | `>= 11.0.1` |

## Framework release lines

`.github/release-policy.json` is the source of this table.

| Line | Branch | Framework | Versions | Status |
| --- | --- | --- | --- | --- |
| main | `main` | .NET 10 with EF Core 10 and .NET 11 with EF Core 11 (generally available) | `1.x`, stable and pre-release | active |

## Platform matrix

| Component | Supported | Tested in CI |
| --- | --- | --- |
| .NET 10 (`net10.0`) | yes | yes, built with SDK 11.0.101 and run on the .NET 10 runtime that SDK 10.0.405 installs, on Linux (`ubuntu-26.04`) |
| .NET 11 (`net11.0`) | yes | yes, SDK 11.0.101 on Linux (`ubuntu-26.04`) |
| Operating systems that .NET 10 and .NET 11 support | yes | Linux only |
| EF Core 10 on SQLite (`Microsoft.EntityFrameworkCore.Sqlite` 10.0.16) | yes | yes |
| EF Core 11 on SQLite (`Microsoft.EntityFrameworkCore.Sqlite` 11.0.1) | yes | yes |
| EF Core 10 on PostgreSQL 15.20, 16.16, 17.12, 18.7 and 19.0 (`Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4) | yes | yes, each server |
| EF Core 11 on PostgreSQL 15.20, 16.16, 17.12, 18.7 and 19.0 (`Npgsql.EntityFrameworkCore.PostgreSQL` 11.0.0) | yes | yes, each server |
| EF Core 10 on MariaDB 10.11, 11.4, 11.8 and 12.3 (`Doka.EntityFrameworkCore.MySql` 10.7.1) | yes | yes, each engine |
| EF Core 11 on MariaDB 10.11, 11.4, 11.8 and 12.3 (`Doka.EntityFrameworkCore.MySql` 11.0.1) | yes | yes, each engine |
| EF Core 10 on MySQL 8.4 and 9.7 (`Doka.EntityFrameworkCore.MySql` 10.7.1) | yes | yes, each engine |
| EF Core 11 on MySQL 8.4 and 9.7 (`Doka.EntityFrameworkCore.MySql` 11.0.1) | yes | yes, each engine |
| CSV after RFC 4180, read and write | yes | yes |
| XLSX Transitional, read and write | yes | yes |
| XLSX Strict and XLSM, read | yes | yes |
| XLS, XLSB and encrypted workbooks | no | yes, as rejected inputs |
| Native AOT | no | no |

The exact images of the database engines are pinned in
`docker/compose.yml`.

`Npgsql.EntityFrameworkCore.PostgreSQL` 11 assumes PostgreSQL 16 unless the
application names its server version
([Npgsql 11.0 release notes](https://www.npgsql.org/efcore/release-notes/11.0.html)).
An application with EF Core 11 on PostgreSQL 15 configures
`UseNpgsql(connection, npgsql => npgsql.SetPostgresVersion(15, 0))`; the
PostgreSQL tests pass the major of their server the same way on both
frameworks.

## Maintenance

Only the latest release receives fixes.

## Test ownership

Every job runs once per target framework; GitHub names it after the calling
job, the row and the framework, for example `unit / Core (net10.0)` and
`unit / Core (net11.0)`.

| Area | Test project | Runs in |
| --- | --- | --- |
| Maps, conversion, reports, resources, diagnostics | `tests/Doka.Tabular.Tests` | `tests-unit.yml`, job `Core` |
| CSV slice | `tests/Doka.Tabular.Csv.Tests` | `tests-unit.yml`, job `Csv` |
| Excel slice and reference workbooks | `tests/Doka.Tabular.Excel.Tests` | `tests-unit.yml`, job `Excel` |
| EF Core targets and journals on SQLite | `tests/Doka.Tabular.EntityFrameworkCore.Tests` | `tests-unit.yml`, job `EF Core` |
| EF Core targets and journals on PostgreSQL | `tests/Doka.Tabular.EntityFrameworkCore.PostgreSql.Tests` | `tests-postgres.yml`, one job per server, for example `PostgreSQL 15` |
| EF Core targets and journals on MariaDB and MySQL | `tests/Doka.Tabular.EntityFrameworkCore.MySql.Tests` | `tests-mysql.yml`, one job per engine, for example `MariaDB 10.11` |
| Shared EF Core cases of the three providers | `tests/Doka.Tabular.EntityFrameworkCore.Specification` | as part of the three EF Core test projects |
| Samples and package README examples | `tests/Doka.Tabular.Samples.Tests` | `tests-unit.yml`, job `Samples` |
| Benchmark profiles | `tests/Doka.Tabular.Benchmarks.Tests` | `tests-unit.yml`, job `Benchmarks` |

## Required behavioral coverage

Tests cover every public import and export overload; the conversion of every
supported type in both directions; the CSV dialect options; the Excel
formats, sheets, layout and limits, also against reference workbooks; every
library error code; the strict and partial strategies; the resource limits
and the removal of temporary files; the EF Core targets, transactions and
journals on every engine of the platform matrix; and the log events and
activities.

`.github/coverage-policy.json` sets these thresholds for the merged reports of
all test jobs of a run. The coverage gate of every pull request enforces them,
and for a release `coverage / Gate`, the job `coverage` of
`.github/workflows/release-candidate.yml`, checks them for the candidate; the
qualification requires that gate and binds its evidence to the release:

| Assembly | Minimum line coverage | Minimum branch coverage |
| --- | --- | --- |
| `Doka.Tabular` | 90 % | 85 % |
| `Doka.Tabular.EntityFrameworkCore` | 92 % | 81 % |

## Performance evidence

`benchmarks/Doka.Tabular.Benchmarks` measures imports and exports of
generated reference profiles in every format, the import into an EF Core
target on SQLite and the export into a file store
([benchmarks](../benchmarks/README.md)). The measurements are diagnostic and
no gate; the tests check the benchmark structure, the profile catalog, that
each profile generates the same input on every run, and that an import of it
returns the expected records and errors.

## Local verification levels

| Level | Command | Covers |
| --- | --- | --- |
| Quick | `dotnet build Doka.Tabular.slnx --configuration Release` | compilation, analyzers, the public API files |
| Core | `dotnet test --project tests/Doka.Tabular.Tests --configuration Release` | maps, conversion, reports, resources |
| Formats | the core command for `tests/Doka.Tabular.Csv.Tests` and `tests/Doka.Tabular.Excel.Tests` | the CSV and Excel slices |
| Database | the core command for each EF Core test project, the MySQL one once per `DOKA_TABULAR_MYSQL_TARGET` and the PostgreSQL one once per `DOKA_TABULAR_POSTGRES_TARGET` | targets and journals on every engine; needs Docker |
| Full | every command of the [required engineering gates](../CONTRIBUTING.md#required-engineering-gates) | what CI checks for a pull request |

## Evidence boundaries

- The tests run on Linux only; Windows and macOS are not exercised.
- The database tests cover the engine versions of the platform matrix, not
  other patch versions or cloud variants of the engines.
- The reference workbooks cover the files that the fixtures list; other
  producers of XLSX can write constructs no test has seen.
- Coverage shows which lines ran, not that every result was checked.
- The benchmarks show the cost on one machine, not on the machine of an
  application.

## Adding or updating support

1. Change the version in `Directory.Packages.props`, or the image tag and
   index digest in `docker/compose.yml`.
2. For a new database engine, add its service to `docker/compose.yml` and the
   matrix of `.github/workflows/tests-mysql.yml` or
   `.github/workflows/tests-postgres.yml`.
3. Restore with `dotnet restore Doka.Tabular.slnx` to update the lock files,
   and run the tests of the affected projects.
4. Update the platform matrix of this document and, for a change of the
   dependencies of a package, the product baseline and the changelog.
