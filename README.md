# Doka.Tabular

[![CI](https://github.com/doka-labs/Doka.Tabular/actions/workflows/ci.yml/badge.svg)](https://github.com/doka-labs/Doka.Tabular/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/Doka.Tabular.svg?label=NuGet)](https://www.nuget.org/packages/Doka.Tabular)
[![NuGet EF Core](https://img.shields.io/nuget/v/Doka.Tabular.EntityFrameworkCore.svg?label=NuGet%20EF%20Core)](https://www.nuget.org/packages/Doka.Tabular.EntityFrameworkCore)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Line coverage](https://doka-labs.github.io/Doka.Tabular/quality/badges/line-coverage.svg)](https://doka-labs.github.io/Doka.Tabular/quality/coverage.html)
[![Branch coverage](https://doka-labs.github.io/Doka.Tabular/quality/badges/branch-coverage.svg)](https://doka-labs.github.io/Doka.Tabular/quality/coverage.html)
[![Quality gate](https://doka-labs.github.io/Doka.Tabular/quality/badges/quality-gate.svg)](https://doka-labs.github.io/Doka.Tabular/quality/gates.html)

Typed CSV and Excel import and export for .NET 10 and .NET 11, with optional EF
Core targets and journals.

- One immutable map per record type describes columns for import and export.
- CSV follows RFC 4180 with explicit dialect rules; Excel reads XLSX
  Transitional, Strict, and XLSM and writes XLSX, without third-party libraries.
- Every call returns a report with status, counters, and stable error codes;
  only programming errors throw.
- Imports can be written to EF Core entities with insert, upsert, and lookup
  targets, savepoints per row, commit groups, and duplicate-file protection.

## Contents

- [When to consider](#when-to-consider)
- [Status](#status)
- [Packages](#packages)
- [Requirements](#requirements)
- [Installation](#installation)
- [Quick start](#quick-start)
- [Documentation](#documentation)
- [Community and support](#community-and-support)
- [License](#license)

## When to consider

Consider Doka.Tabular when an application exchanges records with people or
other systems through CSV and Excel files and needs:

- one typed map that drives import and export in both formats;
- a report with stable error codes per row instead of exceptions, with strict
  or partial import strategies;
- imports into EF Core entities with insert, upsert, and lookup, transactions,
  and protection against importing the same file twice; or
- no third-party dependency: the core package depends only on
  `Microsoft.Extensions.DependencyInjection.Abstractions` and
  `Microsoft.Extensions.Logging.Abstractions`, the EF package only on
  `Microsoft.EntityFrameworkCore.Relational`.

Another library fits better when you need:

- formulas calculated, styling beyond a fixed table layout, or other workbook
  features: [ClosedXML](https://github.com/ClosedXML/ClosedXML) (MIT) or
  [EPPlus](https://github.com/EPPlusSoftware/EPPlus) (commercial license for
  commercial use);
- to read legacy `.xls` or `.xlsb` workbooks:
  [ExcelDataReader](https://github.com/ExcelDataReader/ExcelDataReader) (MIT,
  read only);
- CSV access below a typed map, or .NET Framework and .NET Standard targets:
  [CsvHelper](https://github.com/JoshClose/CsvHelper) (MS-PL or Apache-2.0) or
  [Sylvan.Data.Csv](https://github.com/MarkPflug/Sylvan) (MIT); or
- Native AOT, which Doka.Tabular does not support; see
  [D-029](docs/decisions/D-029-typed-pipeline-compiled-accessors-and-aot-marking.md).

[Limitations](docs/limitations.md) lists every known limit by
responsibility.

## Status

`1.1.0` is the current stable version; the public API changes only as
[Versioning](VERSIONING.md) describes.
[Support and qualification](docs/support-and-qualification.md) lists the
supported platforms and which versions receive fixes.

## Packages

| Package | Content |
| --- | --- |
| `Doka.Tabular` | Maps, conversion, CSV, Excel, reports, diagnostics |
| `Doka.Tabular.EntityFrameworkCore` | EF Core targets, transactions, import and export journals |

## Requirements

.NET 10 or .NET 11. Building the repository uses the SDK pinned in
`global.json`, and the `net10.0` tests and samples run on the .NET 10 runtime;
the database tests and the EF samples start servers with Testcontainers and
need Docker.

Maps compile their accessors and close generic types at run time. The entry
points that build maps or run imports and exports are marked with
`RequiresDynamicCode` and `RequiresUnreferencedCode`, so an application that
trims or publishes native AOT gets the warnings at its call sites.

| Platform | Supported |
| --- | --- |
| .NET | 10 (`net10.0`) and 11 (`net11.0`) |
| Operating systems | those that .NET 10 and .NET 11 support; CI tests on Linux |
| EF Core | 10 on .NET 10 and 11 on .NET 11, for `Doka.Tabular.EntityFrameworkCore` |
| SQLite | through `Microsoft.EntityFrameworkCore.Sqlite` |
| PostgreSQL | 15, 16, 17, 18 and 19 |
| MariaDB | 10.11, 11.4, 11.8 and 12.3 |
| MySQL | 8.4 and 9.7 |
| CSV | RFC 4180, read and write |
| Excel | XLSX Transitional read and write; XLSX Strict and XLSM read |
| Not supported | XLS, XLSB and encrypted workbooks; Native AOT |

[Support and qualification](docs/support-and-qualification.md#platform-matrix)
names the provider packages and versions that CI tests.

## Installation

```sh
dotnet add package Doka.Tabular
dotnet add package Doka.Tabular.EntityFrameworkCore
```

The second package is only needed for EF Core targets and journals.

## Quick start

```csharp
public sealed record Article(string Number, int Stock);

var map = TabularMap.For<Article>()
    .Column(x => x.Number, index: 0)
    .Column(x => x.Stock, index: 1, configure: c => c.Validate(stock => stock >= 0))
    .Build();

var csv = new CsvFormat(new CsvFormatOptions());
var report = await csv.ImportAsync(stream, map,
    new CsvImportOptions { Strategy = ImportStrategy.Partial }, cancellationToken);

foreach (var error in report.Errors)
{
    Console.WriteLine($"{error.Code} in record {error.Location.RecordNumber}");
}

var excel = new ExcelFormat(new ExcelFormatOptions());
await excel.ExportAsync(report.Items!, map, "articles.xlsx", cancellationToken);
```

### CSV

The dialect and the header mode are options of the format or of one call.
Headers come from the map and bind the columns by name.

```csharp
var contactMap = TabularMap.For<Contact>()
    .Column(x => x.Number, index: 0, configure: c => c.Header("Number"))
    .Column(x => x.Email, index: 1, configure: c => c.Header("Email").Required())
    .Build();

var csv = new CsvFormat(new CsvFormatOptions
{
    Import = new CsvImportOptions { Delimiter = ';', Binding = ColumnBinding.ByHeaderName },
    Export = new CsvExportOptions { Delimiter = ';', WriteHeader = true }
});
var report = await csv.ImportAsync("contacts.csv", contactMap, cancellationToken);
```

[CSV](docs/guides/csv.md) describes the dialect, the header modes and the
format check.

### Excel

Imports choose a sheet and the binding of the columns; exports write native
cells and can lay out the data as an Excel table.

```csharp
var report = await excel.ImportAsync("contacts.xlsx", contactMap,
    new ExcelImportOptions
    {
        SheetName = TabularSheetName.Create("Contacts"),
        Binding = ColumnBinding.ByHeaderName
    },
    cancellationToken);

await excel.ExportAsync(report.Items!, contactMap, "contacts-checked.xlsx",
    new ExcelExportOptions
    {
        SheetName = TabularSheetName.Create("Contacts"),
        WriteHeader = true,
        Layout = new ExcelLayoutOptions { Mode = ExcelLayoutMode.Table, HeaderBold = true }
    },
    cancellationToken);
```

[Excel](docs/guides/excel.md) describes the formats, the reading rules and the
layout.

### Workbooks with several sheets

One call writes or reads several sheets, each with its own map.

```csharp
var workbook = ExcelExport.Create()
    .Add(TabularSheetName.Create("Customers"), customers, customerMap,
        new ExcelSheetExportOptions { WriteHeader = true })
    .Add(TabularSheetName.Create("Orders"), orders, orderMap)
    .Build();
await excel.ExportAsync(workbook, "orders.xlsx", cancellationToken);

var definition = ExcelImport.Create();
var customerSheet = definition.Add(TabularSheetName.Create("Customers"), customerMap);
var orderSheet = definition.Add(TabularSheetName.Create("Orders"), orderMap);
var workbookReport = await excel.ImportAsync("orders.xlsx", definition.Build(), cancellationToken);
var importedCustomers = workbookReport.Get(customerSheet).Items;
```

[Several sheets](docs/guides/excel.md#several-sheets) covers strict imports
over all sheets and a transaction per sheet.

### EF Core targets

A target writes the imported records into entities through their own factory
and change methods; a match on a unique key decides between create and update.

```csharp
public sealed class User
{
    public long Id { get; private set; }

    public int PersonnelNumber { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public static User Create(int personnelNumber, string email) =>
        new() { PersonnelNumber = personnelNumber, Email = email };

    public void ChangeEmail(string email) => Email = email;
}

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<User>().HasIndex(user => user.PersonnelNumber).IsUnique();
}

public sealed record UserDto(int PersonnelNumber, string Email);

var userMap = TabularMap.For<UserDto>()
    .Column(x => x.PersonnelNumber, index: 0)
    .Column(x => x.Email, index: 1, configure: c => c.Required())
    .Build();

var users = TabularDatabase.ForFactory(contextFactory).PrepareUpsert<UserDto, User>(
    set: context => context.Users,
    match: TabularMatch.For<UserDto, User>(userMap)
        .Part(dto => dto.PersonnelNumber, user => user.PersonnelNumber)
        .UseUniqueKey()
        .Build(),
    create: dto => User.Create(dto.PersonnelNumber, dto.Email),
    update: (user, dto) => user.ChangeEmail(dto.Email));

var userReport = await csv.ImportAsync(stream, userMap, users, cancellationToken);
```

[Entity Framework Core](docs/guides/entity-framework-core.md) describes insert,
upsert and lookup, several targets per row and the transactions.

### Journals

An import journal claims the bytes of a file per scope, so the same file is
skipped or rejected the second time.

```csharp
services.AddDbContextFactory<AppDbContext>(options => options
    .UseSqlite(connectionString)
    .UseTabularJournal());

var journal = TabularJournal.ForFactory(contextFactory);
var destination = users.WithImportLog(journal, new TabularImportLogOptions
{
    Scope = JournalScope.Create("users"),
    FileName = "users.csv",
    DuplicateBehavior = ImportDuplicateBehavior.Skip
});
var journalReport = await csv.ImportAsync(stream, userMap, destination, cancellationToken);
// journalReport.Journal.Decision: Processed, Skipped, RejectedDuplicate, or Running
```

[Journals](docs/guides/journals.md) covers unresolved imports, stored exports
and cleanup.

### Reports

Every call returns a report; the errors carry stable codes and locations and
serialize with System.Text.Json for a frontend.

```csharp
Console.WriteLine($"{report.Status}: {report.RowsImported} imported, {report.RowsRejected} rejected");

foreach (var error in report.Errors)
{
    Console.WriteLine($"{error.Code} in row {error.Location.RowNumber}, column {error.Location.ColumnKey}");
}

var json = JsonSerializer.Serialize(report.Errors);
```

[Errors and reports](docs/guides/errors-and-reports.md) lists the strategies,
the error object and the report properties.

## Documentation

- [Documentation](docs/README.md): guides from getting started to journals,
  troubleshooting, limitations, architecture, security and the release
  process.
- [API reference](https://doka-labs.github.io/Doka.Tabular/): every public type
  and member and the meaning of every error code.
- [Architecture decisions](docs/decisions/README.md): the reasons behind the
  contracts.
- [Samples](samples/README.md): runnable programs for an ASP.NET Core
  controller and a minimal API, EF Core imports and exports, journals,
  multi-sheet workbooks, several targets per row, nested maps, and SFTP
  transfer.
- [Changelog](CHANGELOG.md) and [roadmap](ROADMAP.md).

## Community and support

Doka.Tabular follows the organization-wide policies of Doka Labs and adds
what applies to it only:

- [Support channels and maintenance](SUPPORT.md)
- [Contributing](CONTRIBUTING.md)
- [Code of Conduct](https://github.com/doka-labs/.github/blob/main/CODE_OF_CONDUCT.md)
- [Security policy and private vulnerability reporting](SECURITY.md)
- [Governance and responsibilities](https://github.com/doka-labs/.github/blob/main/GOVERNANCE.md)

The project is maintained by Dominic Kalkbrenner; roles and decisions are
described in the governance.

## License

The code is MIT-licensed. See [LICENSE](LICENSE). The
[Code of Conduct](https://github.com/doka-labs/.github/blob/main/CODE_OF_CONDUCT.md#attribution)
is separately licensed under
[CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
