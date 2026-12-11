# Secure development

## Review the boundary that changed

A pull request that changes a trust boundary of the
[security design](security-design.md#trust-boundaries) updates the threats,
controls and assurance cases there and the invariants in
[SECURITY.md](../../SECURITY.md) in the same pull request; the review checks
that the controls still hold. Every pull request needs one approval and
resolved review threads under the ruleset `main` before it can be merged.

## Developer knowledge

The [contributing guide](../../CONTRIBUTING.md) lists the product rules, the
[architecture decisions](../decisions/README.md) record the reasons behind
each contract, and the security design names the threats a change must keep
in mind.

## Input validation

| Untrusted input | Where it is checked | Evidence |
| --- | --- | --- |
| Size of any input file | `MaxInputBytes` and `MaxFieldCharacters` of the format options bound the bytes read and the characters of every field, also of unmapped fields; a reached limit ends the call with `tabular.resource.limitExceeded` ([ResourceLimits.cs](../../src/Doka.Tabular/Resources/ResourceLimits.cs)) | `ImportAsync_MaxInputBytesOneByteBelowTheInput_IsALimitError` and `ImportAsync_MaxFieldCharacters_AppliesToUnmappedFieldsAsWell` in [CsvStreamAndResourceTests.cs](../../tests/Doka.Tabular.Csv.Tests/CsvStreamAndResourceTests.cs) |
| CSV text: container check | the first bytes must not be a ZIP or CFB signature; otherwise `tabular.schema.formatMismatch` before the first record ([ContentSignatures.cs](../../src/Doka.Tabular/Resources/ContentSignatures.cs), [CsvImportFormat.cs](../../src/Doka.Tabular/Csv/CsvImportFormat.cs)) | `ImportAsync_ContainerSignature_IsAFormatMismatchBeforeTheFirstRecord` in [CsvEncodingTests.cs](../../tests/Doka.Tabular.Csv.Tests/CsvEncodingTests.cs) |
| CSV text: delimiter detection | with `DelimiterCandidates`, each candidate reads only the header record or the first 20 records under the quoting rules and the field limit; exactly one fitting candidate is used, several or none while one occurs are `tabular.schema.formatMismatch`, and a forward-only input is read once into the import buffer within its limits ([CsvDelimiterDetector.cs](../../src/Doka.Tabular/Csv/CsvDelimiterDetector.cs)) | `ImportAsync_TwoCandidatesFitEveryRecord_IsAFormatMismatchNamingThemWithoutRecords` in [CsvDelimiterDetectionTests.cs](../../tests/Doka.Tabular.Csv.Tests/CsvDelimiterDetectionTests.cs); `ImportAsync_EveryCandidateBeyondMaxFieldCharacters_IsALimitError` and `ImportAsync_ForwardOnlyStreamBeyondTheImportBufferWithoutSpill_IsALimitError` in [CsvDelimiterDetectionTests.Inputs.cs](../../tests/Doka.Tabular.Csv.Tests/CsvDelimiterDetectionTests.Inputs.cs) |
| CSV text: encoding and structure | invalid bytes of the chosen encoding are errors; the reader accepts the RFC 4180 grammar with the configured dialect, and an unclosed quote, a single LF under `RequireCrLf` or a record shorter than the highest mapped index is rejected ([Csv](../../src/Doka.Tabular/Csv/)) | `ImportAsync_Windows1252Bytes_FailUnderUtf8` in [CsvEncodingTests.cs](../../tests/Doka.Tabular.Csv.Tests/CsvEncodingTests.cs); `ImportAsync_SingleLfWithCrLfRequired_IsAParserError`, `ImportAsync_UnclosedQuoteWithLineBreaksAllowed_AbortsAndKeepsNothingFromThePartialFile` and `ImportAsync_MinimumWidthBelowTheHighestMappedIndex_IsAMissingColumn` in [CsvSyntaxTests.cs](../../tests/Doka.Tabular.Csv.Tests/CsvSyntaxTests.cs) |
| XLSX and XLSM packages: container and type | a CFB container (XLS or an encrypted workbook) is `tabular.schema.unsupportedFormat`, other content without a ZIP signature `tabular.schema.formatMismatch`; only the content types of an XLSX or XLSM workbook part are accepted, XLSB and every other type are rejected; `ExpectedVariant` narrows the accepted variant ([ExcelPackage.cs](../../src/Doka.Tabular/Excel/ExcelPackage.cs)) | `ImportAsync_CsvContentAsExcel_IsAFormatMismatch`, `ImportAsync_ZipWithoutWorkbook_IsAnUnsupportedFormat`, `ImportAsync_DamagedZip_IsASyntaxErrorBeforeTheFirstRecord` and `ImportAsync_ExpectedVariantXlsmForAnXlsx_IsAFormatMismatch` in [ExcelReadTests.cs](../../tests/Doka.Tabular.Excel.Tests/ExcelReadTests.cs); `ImportAsync_UnsupportedFormats_AreRejectedFromAPath` in [ReferenceFileTests.cs](../../tests/Doka.Tabular.Excel.Tests/ReferenceFileTests.cs) |
| XLSX and XLSM packages: expansion | every part is counted while it is unpacked against `MaxExpandedBytes`, 1 GiB by default, with one budget per call ([ExpansionBudget.cs](../../src/Doka.Tabular/Excel/ExpansionBudget.cs), [ExpansionCountingStream.cs](../../src/Doka.Tabular/Excel/ExpansionCountingStream.cs)) | `ImportAsync_ExpandedBytes_AreLimitedWhileUnpacking` and `ExcelFormatOptions_Default_LimitsExpandedBytesToOneGibibyte` in [ExcelReadTests.cs](../../tests/Doka.Tabular.Excel.Tests/ExcelReadTests.cs) |
| XLSX and XLSM packages: XML | every XML reader prohibits DTD processing and has no resolver for external references ([ExcelXml.cs](../../src/Doka.Tabular/Excel/ExcelXml.cs)); a shared string is judged by its decoded length against `MaxFieldCharacters` | `ImportAsync_DtdInPackageXml_IsRejected` in [ExcelReadTests.cs](../../tests/Doka.Tabular.Excel.Tests/ExcelReadTests.cs); `OpenAsync_SharedStringBeyondTheLimitAfterDecoding_IsNotHeld` in [ExcelSharedStringTests.cs](../../tests/Doka.Tabular.Excel.Tests/ExcelSharedStringTests.cs) |
| Field values of both formats | each value is converted exactly to the type of its column; a value outside the range or format of the type, an empty required value or a value that fails a rule of the map is a field error of its record ([Conversion](../../src/Doka.Tabular/Conversion/)) | `ImportAsync_IntegerOneBeyondItsRange_IsOutOfRange` and `ImportAsync_DecimalInvalidGrouping_IsAFormatError` in [ConversionTests.cs](../../tests/Doka.Tabular.Tests/ConversionTests.cs) |

Each check accepts what is valid and rejects the rest; none is a list of
forbidden values. Macros and formulas of a read workbook are never run; a
stored formula result is read as the value the workbook claims, and
`RejectFormulas()` rejects the formula cells of a column.

## Hardening

| Mechanism | Where it is turned on |
| --- | --- |
| Nullable reference types, analyzers at `latest-Recommended`, code style in the build and warnings as errors | `Directory.Build.props` |
| Public API files, so that every change of the public API is visible | `Microsoft.CodeAnalysis.PublicApiAnalyzers` in `src/Directory.Build.props` |
| No `unsafe` code in the packages | no project sets `AllowUnsafeBlocks` |
| Trim and AOT analyzers, so that every entry point that compiles accessors at run time is marked with `RequiresDynamicCode` and `RequiresUnreferencedCode` | `IsAotCompatible` in `src/Directory.Build.props` |
| No external resources when reading a workbook | [assurance case](security-design.md#no-external-resources-when-reading-a-workbook) |
| Bounded expansion of a workbook | [assurance case](security-design.md#bounded-expansion-of-a-workbook) |
| No formulas in exported workbooks | [assurance case](security-design.md#no-formulas-in-exported-workbooks) |
| No source values in messages and logs | [assurance case](security-design.md#no-source-values-in-messages-and-logs) |
| Own temporary files are removed on success, failure and cancellation; an export into a path replaces the target only by an atomic rename | [resources and limits guide](../guides/resources-and-limits.md#streams-and-paths) |

The analyzers mark the entry points; the packages make no Native AOT promise
([D-029](../decisions/D-029-typed-pipeline-compiled-accessors-and-aot-marking.md)).

## Static analysis and dependency review

| Check | Where it runs | What it blocks |
| --- | --- | --- |
| .NET analyzers at `latest-Recommended` with warnings as errors, and code style in the build (`Directory.Build.props`) | every build, locally and in CI | a build with an analyzer warning |
| Code style (`code-style.yml`) | `.github/workflows/ci.yml` | the required check `required / Required` |
| CodeQL default setup for C# and GitHub Actions | GitHub code scanning on pull requests and weekly | a merge with an error or a high or critical security alert (ruleset `main`) |
| Workflow lint: actionlint, zizmor and shellcheck (`workflow-lint.yml`) | `.github/workflows/ci.yml` | the required check `required / Required` |
| Dependency review (`dependency-review.yml`) | `.github/workflows/dependency-review.yml` on pull requests | the required check `dependency-review / Review` for a vulnerable or disallowed dependency |
| NuGet audit of every project for direct and transitive advisories (`dependency-audit.yml`) | every night on `main`, on other active lines through `release-lines.yml` | nothing in regular builds; the audit run fails and shows the advisory |
| Dependabot updates for NuGet, the .NET SDK, GitHub Actions and the database images | `.github/dependabot.yml` | nothing; each update runs the CI of its line |
| Actions pinned by full commit SHA | the Actions policy of the repository | a workflow that uses an action by tag |

## Dynamic analysis evidence

The test projects exercise the readers with malformed and limit-exceeding
inputs: workbooks with a DTD, packages that expand beyond their limit,
reference workbooks of several producers, and property-based tests with
FsCheck that generate new values on every run. The EF Core tests run against
real servers of every engine in containers. The
[test ownership](../support-and-qualification.md#test-ownership) lists the
projects. No fuzzing beyond the property-based tests runs.

## Cryptographic boundary

Doka.Tabular encrypts and decrypts nothing and takes no passwords; encrypted
workbooks are rejected. It uses SHA-256 from the base class library to
identify the bytes of an imported file and the scope of a journal claim; the
hash detects a repeated file, it does not protect secrets. Signing of tags,
packages and attestations happens in the release workflows, not in the
library.

## Reports, advisories, and credentials

- Vulnerabilities are reported privately as the
  [security policy](../../SECURITY.md) describes; private vulnerability
  reporting is enabled for the repository.
- Secret scanning with push protection is enabled for the repository.
- The repository holds no credentials. The release obtains a short-lived
  nuget.org API key through Trusted Publishing in the publish job; the only
  stored secret is the nuget.org user name `NUGET_USER` of the `nuget`
  environment.

## Primary sources

- [GitHub: About code scanning with CodeQL](https://docs.github.com/en/code-security/code-scanning/introduction-to-code-scanning/about-code-scanning-with-codeql)
- [GitHub: About dependency review](https://docs.github.com/en/code-security/supply-chain-security/understanding-your-software-supply-chain/about-dependency-review)
- [NuGet: Auditing package dependencies](https://learn.microsoft.com/nuget/concepts/auditing-packages)
- [GitHub: About secret scanning](https://docs.github.com/en/code-security/secret-scanning/introduction/about-secret-scanning)
- [NuGet: Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing)
