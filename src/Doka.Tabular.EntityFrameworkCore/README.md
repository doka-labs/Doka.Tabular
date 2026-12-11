# Doka.Tabular.EntityFrameworkCore

Writes the records of a [Doka.Tabular](https://www.nuget.org/packages/Doka.Tabular)
import into EF Core entities with insert, upsert and lookup targets, row
savepoints and commit groups, and records imports and exports in journals that
detect a file imported twice. For applications that store imported records
with EF Core on a relational database.

## Features

- Insert new records, update existing ones or look up entities, matched on the
  primary key or on a unique key.
- Create and change entities through their own factory methods and map their
  exceptions and database errors to own error codes.
- Write several entities per row, with values such as generated ids passed
  from one target to the next.
- Commit a strict import in one transaction or a partial import in commit
  groups; a row that fails is reset through its savepoint.
- Write while the file is read, without holding its rows in memory: a partial
  import commits each group as it reads, a strict or keyed one checks the file
  first and writes in a second read.
- Write into a transaction of the application, which Tabular never commits.
- Skip or reject a file that was already imported, recognized by the SHA-256
  hash of its bytes in an import journal.
- Clarify an import whose commit outcome is unknown from the commit evidence
  in the journal.
- Store exported files with a retention period and record them in an export
  journal.

## Compatibility

| Package | .NET | EF Core | Databases |
| --- | --- | --- | --- |
| `1.x` | 10 (`net10.0`) | 10 | SQLite; PostgreSQL 15, 16, 17, 18 and 19; MariaDB 10.11, 11.4, 11.8 and 12.3; MySQL 8.4 and 9.7 |
| `1.x` | 11 (`net11.0`) | 11 | SQLite; PostgreSQL 15, 16, 17, 18 and 19; MariaDB 10.11, 11.4, 11.8 and 12.3; MySQL 8.4 and 9.7 |

`Npgsql.EntityFrameworkCore.PostgreSQL` 11 assumes PostgreSQL 16; with EF
Core 11 on PostgreSQL 15, name the server version with
`UseNpgsql(connection, npgsql => npgsql.SetPostgresVersion(15, 0))`.

## Installation

The package targets `net10.0` and `net11.0` and depends on `Doka.Tabular` and
`Microsoft.EntityFrameworkCore.Relational` of the EF Core major of the
framework, which NuGet installs with it. The application adds the EF Core
provider of its database for the same major.

```sh
dotnet add package Doka.Tabular.EntityFrameworkCore
```

## Getting started

The example imports a CSV stream into the users table: a record with a known
personnel number updates its user, any other record creates one.

```csharp
var database = TabularDatabase.ForFactory(contextFactory);

var users = database.PrepareUpsert<UserDto, User>(
    set: context => context.Users,
    match: TabularMatch.For<UserDto, User>(map)
        .Part(dto => dto.PersonnelNumber, user => user.PersonnelNumber)
        .UseUniqueKey()
        .Build(),
    create: dto => User.Create(dto.PersonnelNumber, dto.Email, dto.Name),
    update: (user, dto) => user.Change(dto.Email, dto.Name));

var csv = new CsvFormat(new CsvFormatOptions());
var report = await csv.ImportAsync(source, map, users, cancellationToken);
Console.WriteLine($"{report.Status}: {report.RowsImported} rows imported");
```

## Examples

### Insert new records in commit groups

The example inserts the valid records of a partial import in groups of 500,
skips users that already exist and maps an exception of the entity to an own
error code.

```csharp
var users = database.PrepareInsert<UserDto, User>(
        set: context => context.Users,
        create: dto => User.Create(dto.PersonnelNumber, dto.Email, dto.Name),
        match: match,
        errors: errors => errors
            .Expect<InvalidUserException>(TabularErrorCode.Create("user.invalid")))
    .WithOptions(new TabularWriteOptions { CommitGroupSize = 500 });

var report = await csv.ImportAsync(source, map, users,
    new CsvImportOptions { Strategy = ImportStrategy.Partial }, cancellationToken);
```

### Import inside the application's transaction

The example writes the rows into a transaction the application opened; the
rows are committed only when the application commits.

```csharp
await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

var users = TabularDatabase.ForContext(context)
    .PrepareUpsert<UserDto, User>(context => context.Users, match,
        create: dto => User.Create(dto.PersonnelNumber, dto.Email, dto.Name),
        update: (user, dto) => user.Change(dto.Email, dto.Name))
    .WithOptions(new TabularWriteOptions { JoinExistingTransaction = true });

var report = await csv.ImportAsync(source, map, users, cancellationToken);
if (report.Status == ReportStatus.Succeeded)
{
    await transaction.CommitAsync(cancellationToken);
}
```

### Skip a file that was already imported

The example registers the journal tables in the context and skips a file whose
bytes were already imported in the scope `users`.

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
var report = await csv.ImportAsync(source, map, destination, cancellationToken);
Console.WriteLine(report.Journal!.Decision);
```

## Related packages

| Package | Purpose |
| --- | --- |
| [Doka.Tabular](https://www.nuget.org/packages/Doka.Tabular) | Typed CSV and Excel import and export with immutable column maps and reports; installed with this package. |

## Documentation

- [Repository README](https://github.com/doka-labs/Doka.Tabular/blob/main/README.md)
- [Entity Framework Core](https://github.com/doka-labs/Doka.Tabular/blob/main/docs/guides/entity-framework-core.md)
- [Journals](https://github.com/doka-labs/Doka.Tabular/blob/main/docs/guides/journals.md)
- [Errors and reports](https://github.com/doka-labs/Doka.Tabular/blob/main/docs/guides/errors-and-reports.md)
- [API reference](https://doka-labs.github.io/Doka.Tabular/)

## Feedback and support

Report problems and ideas in the
[issues](https://github.com/doka-labs/Doka.Tabular/issues); the
[support policy](https://github.com/doka-labs/Doka.Tabular/blob/main/SUPPORT.md)
describes the channels and what is maintained.

## License

The package is licensed under `MIT`; see
[LICENSE](https://github.com/doka-labs/Doka.Tabular/blob/main/LICENSE).
