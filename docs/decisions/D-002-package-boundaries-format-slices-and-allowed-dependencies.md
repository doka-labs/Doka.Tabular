---
id: D-002
status: implemented
date: 2026-12-11
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "Which packages Tabular ships, how CSV and Excel are organized, and which dependencies they may have"
supersedes: []
superseded-by: []
amends: []
amended-by: []
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-002 -- Package boundaries, format slices and allowed dependencies

## Context and Problem Statement

The library reads and writes CSV and Excel and can write imports into EF Core
targets. A common entry point chooses the format per call and needs both
format types and their options. Separate CSV and Excel packages above a shared
core would have to be referenced by that core, which is a cycle. At the same
time the formats should stay separable in the code, and further formats should
be addable without touching the existing ones. Excel support could rely on a
third-party library or be implemented on the base class library.
Applications with a dependency container register the formats and the common
entry points with the same wiring each time; a registration method in the core
needs `IServiceCollection` from
`Microsoft.Extensions.DependencyInjection.Abstractions`.

## Decision Drivers

- No package cycles and a small number of packages to version.
- CSV and Excel stay independent of each other in the code.
- Few third-party dependencies, so the supply chain stays reviewable.
- Exports from EF queries work without an EF reference in the core.
- Applications with a dependency container register the formats without own
  wiring code.

## Considered Options

- Core package with CSV and Excel slices, separate EF package
- Separate packages per format above a core
- Excel through a third-party library
- Container registration in a separate package above the core

## Decision Outcome

Chosen option: "Core package with CSV and Excel slices, separate EF package",
because it keeps the entry point free of cycles, keeps the formats separable,
and needs no third-party library for the formats.

### Consequences

- Good, because `Doka.Tabular` depends only on
  `Microsoft.Extensions.DependencyInjection.Abstractions`,
  `Microsoft.Extensions.Logging.Abstractions`, and the BCL; the logging
  package already depends on the container abstractions, so the restore graph
  of an application does not grow.
- Good, because `AddTabular()` in the core registers both formats and both
  entry points without a further package to version.
- Good, because `Doka.Tabular.EntityFrameworkCore` depends on
  `Microsoft.EntityFrameworkCore.Relational` and the core only.
- Good, because exports accept `IQueryable<T>` in the core through
  `System.Linq`, so EF queries are exported without an EF reference.
- Bad, because the own XLSX reader and writer have to follow the format
  specification and are maintained in this repository.
- Bad, because applications without a dependency container still receive the
  container abstractions as a direct package dependency.

### Confirmation

- Performed 2026-11-17: the solution builds; the project files reference only
  the packages named above.
- Performed 2026-11-17: no type in `Csv/` uses a type from `Excel/` and the
  reverse; both use only the shared pipeline.
- Performed 2026-11-17: the EF export specification exports a `DbSet` and a
  filtered query through the core overload on SQLite, PostgreSQL, and MariaDB.
- Performed 2026-11-18: the packed `Doka.Tabular` and
  `Doka.Tabular.EntityFrameworkCore` packages list only the dependencies named
  above, and their assemblies contain no `JetBrains.Annotations` attribute.
- Performed 2026-12-10: the solution builds without warnings with
  `IsAotCompatible`; `Doka.Tabular.csproj` references
  `Microsoft.Extensions.DependencyInjection.Abstractions` and
  `Microsoft.Extensions.Logging.Abstractions` only, the packed `Doka.Tabular`
  lists exactly these two dependencies, and the container implementation
  `Microsoft.Extensions.DependencyInjection` is referenced by
  `Doka.Tabular.Tests` alone.
- Performed 2026-12-10: `ServiceRegistrationTests` resolve both formats and
  both entry points as the same singletons from the root and a scope, import
  and export CSV and Excel through them, apply CSV and Excel settings, use the
  logger factory and time provider of the container for default settings,
  keep explicit and missing values (the latter as configuration errors), keep
  a format or entry point registered before, register each type once on a
  second call with the settings of the first, run the settings action once,
  and reject null arguments by name.
- Performed 2026-12-11: `ServiceRegistrationTests` show for CSV and Excel
  that `UseContainerServices` is on by default, that with it on the logger
  factory and the clock of the container are used even when the settings
  name others, that the settings stay when the container lacks them, and
  that with it off the settings are used as given, including a silent
  `NullLoggerFactory.Instance` next to a container logger factory and a
  `null` logger factory reported as configuration error.

## Pros and Cons of the Options

### Core package with CSV and Excel slices, separate EF package

- Good, because the common entry point can reference both formats without a
  cycle.
- Good, because the slices `Csv/` and `Excel/` depend only on the shared
  pipeline, never on each other, and a further format can be added as another
  slice.
- Bad, because an application that needs only CSV still receives the Excel
  code in the same assembly.

### Separate packages per format above a core

- Good, because applications reference only the format they need.
- Bad, because the common entry point in the core would need the format
  packages, which creates a cycle or a fourth entry package.

### Excel through a third-party library

- Good, because reading and writing workbooks would need less own code.
- Bad, because the package would depend on a large external library with its
  own release cycle, license terms, and memory behavior that the resource
  contract cannot bound.

### Container registration in a separate package above the core

- Good, because `Doka.Tabular` would keep a single direct dependency.
- Bad, because a third package would be versioned, released, and documented
  for one registration method, and applications would reference it next to
  the core for a few lines of wiring.
- Bad, because the container abstractions reach every application through
  `Microsoft.Extensions.Logging.Abstractions` anyway, so the separate package
  would not remove them from the restore graph.

## More Information

The slices live in the namespaces `Doka.Tabular.Csv` and `Doka.Tabular.Excel`
inside the core assembly. The Excel slice uses `ZipArchive` and
`XmlReader`/`XmlWriter` from the BCL; DTDs and external references are
disabled for every XML read. The common entry point is decided in
[D-013](D-013-common-entry-point-and-per-call-options.md).

`JetBrains.Annotations` is a build-only reference (`PrivateAssets="all"`) of
the libraries, the test applications, the specification library, and the
samples. Its attributes are conditional on `JETBRAINS_ANNOTATIONS`, so they are
not compiled into the assemblies, and the packed packages do not list it as a
dependency. `[PublicAPI]` on the public types tells Rider that applications
outside the solution use them; `[UsedImplicitly]` marks types that Tabular or
JSON create through reflection. The declared public API remains the one in
`PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`, checked by
`Microsoft.CodeAnalysis.PublicApiAnalyzers`; the annotations do not replace it.

`AddTabular()` and `AddTabular(Action<TabularServiceOptions>)` live in
`Formats/` next to the common entry point. They register `CsvFormat`,
`ExcelFormat`, `TabularImport`, and `TabularExport` as singletons with
`TryAddSingleton` and factories, so a type that is already registered keeps
its registration, a second call adds nothing, and no instance is created by
reflection. The settings action runs once during the call. The explicit
switch `TabularServiceOptions.UseContainerServices` decides where the formats
take their logger factory and clock from; no default instance is treated as
"not set". With `true`, the default, both formats always take the
`ILoggerFactory` and the `TimeProvider` of the container when it has them,
and the values in the format settings are used only when the container lacks
one. With `false`, the format settings are used exactly as given, so
`NullLoggerFactory.Instance` keeps a format silent next to a container logger
factory, and `null` stays the configuration error the format reports. The
[getting started guide](../guides/getting-started.md) describes the
registration.

### Re-evaluation Triggers

- A new format with its own large dependency is requested.
- Applications report the assembly size of the unused format as a problem.
- The BCL loses a capability the Excel slice relies on.
- `Microsoft.Extensions.Logging.Abstractions` stops depending on
  `Microsoft.Extensions.DependencyInjection.Abstractions`.
- Applications need the logger factory of the container but their own clock,
  or the reverse, so that one switch for both services no longer fits.

### Decision History

- 2026-11-17: Decision recorded with status proposed.
- 2026-11-18: `JetBrains.Annotations` added as a build-only reference for
  IDE annotations; the runtime dependencies are unchanged.
- 2026-11-21: Status changed from proposed to accepted.
- 2026-11-21: Status changed from accepted to implemented.
- 2026-12-10: `Microsoft.Extensions.DependencyInjection.Abstractions` allowed
  for `Doka.Tabular`, so that `AddTabular()` registers the formats and the
  common entry points in a dependency container.
- 2026-12-11: The formats registered by `AddTabular()` take the logger factory
  and the clock of the container through the explicit switch
  `TabularServiceOptions.UseContainerServices` instead of treating the default
  instances as unset.

### Implementation References

- [Doka.Tabular.csproj](../../src/Doka.Tabular/Doka.Tabular.csproj)
- [Csv slice](../../src/Doka.Tabular/Csv/CsvFormat.cs)
- [Excel slice](../../src/Doka.Tabular/Excel/ExcelFormat.cs)
- [Doka.Tabular.EntityFrameworkCore.csproj](../../src/Doka.Tabular.EntityFrameworkCore/Doka.Tabular.EntityFrameworkCore.csproj)
- [ExportSpecification.cs](../../tests/Doka.Tabular.EntityFrameworkCore.Specification/Cases/ExportSpecification.cs)
- [TabularServiceCollectionExtensions.cs](../../src/Doka.Tabular/Formats/TabularServiceCollectionExtensions.cs)
- [TabularServiceOptions.cs](../../src/Doka.Tabular/Formats/TabularServiceOptions.cs)
- [ServiceRegistrationTests.cs](../../tests/Doka.Tabular.Tests/ServiceRegistrationTests.cs)
- [ServiceRegistrationTests.Logging.cs](../../tests/Doka.Tabular.Tests/ServiceRegistrationTests.Logging.cs)
- [ServiceRegistrationTests.Clock.cs](../../tests/Doka.Tabular.Tests/ServiceRegistrationTests.Clock.cs)

### Sources

- [JetBrains.Annotations 2026.2.0 on NuGet, MIT license](https://www.nuget.org/packages/JetBrains.Annotations) (primary source; retrieved 2026-11-18)
- [Rider code annotation attributes](https://www.jetbrains.com/help/rider/Reference__Code_Annotation_Attributes.html) (primary source; retrieved 2026-11-18)
- [Public API analyzers](https://github.com/dotnet/roslyn-analyzers/blob/main/src/PublicApiAnalyzers/PublicApiAnalyzers.Help.md) (primary source; retrieved 2026-11-18)
- [Microsoft.Extensions.DependencyInjection.Abstractions 10.0.16 on NuGet, MIT license](https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection.Abstractions/10.0.16) (primary source; retrieved 2026-12-10)
- [Microsoft.Extensions.Logging.Abstractions 10.0.16 package manifest](https://api.nuget.org/v3-flatcontainer/microsoft.extensions.logging.abstractions/10.0.16/microsoft.extensions.logging.abstractions.nuspec) (primary source; retrieved 2026-12-10)
  It lists `Microsoft.Extensions.DependencyInjection.Abstractions` 10.0.16 as
  the dependency of the `net10.0` group.
- [ServiceCollectionDescriptorExtensions.TryAddSingleton](https://learn.microsoft.com/dotnet/api/microsoft.extensions.dependencyinjection.extensions.servicecollectiondescriptorextensions.tryaddsingleton) (primary source; retrieved 2026-12-10)
  It adds the service only if the service type has not already been
  registered.
