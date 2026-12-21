namespace Doka.Tabular.EntityFrameworkCore.MySql.Tests;

/// <summary>
/// The test databases compare text with utf8mb4_unicode_ci, so the server returns candidates that differ in case; the
/// comparer of the match decides whether such a candidate is the record. PostgreSQL compares case-sensitively by
/// default and cannot show this, which is why the cases are not part of the shared specification.
/// </summary>
public sealed class MySqlCollationTests
{
    private static readonly CsvFormat s_csv = new(new CsvFormatOptions());

    private readonly MySqlServer _server;

    public MySqlCollationTests(
        MySqlServer server
    )
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static CsvImportOptions Partial => new() { Strategy = ImportStrategy.Partial };

    [Fact]
    public async Task ImportAsync_DefaultComparerAndCandidateFoundByTheCaseInsensitiveCollation_IsNotFound()
    {
        // Arrange
        await using var database = await _server.CreateAsync(Token);
        await database.SeedAsync(User.Create(1, "ABC@example.org", "Stored"));
        var lookup = TabularDatabase
            .ForFactory(database.Factory)
            .PrepareLookup(set: context => context.Users, match: EmailMatch());

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv("1,abc@example.org,Row"),
            TestMaps.Users,
            lookup,
            Partial,
            Token);

        // Assert
        Assert.Equal(
            TabularErrorCodes.Lookup.NotFound,
            Assert.Single(report.Errors)
                .Code);
    }

    [Fact]
    public async Task ImportAsync_CaseInsensitiveComparerAndCandidateFoundByTheCollation_FindsTheRecord()
    {
        // Arrange
        await using var database = await _server.CreateAsync(Token);
        await database.SeedAsync(User.Create(1, "ABC@example.org", "Stored"));
        var lookup = TabularDatabase
            .ForFactory(database.Factory)
            .PrepareLookup(set: context => context.Users, match: EmailMatch(StringComparer.OrdinalIgnoreCase));

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv("1,abc@example.org,Row"),
            TestMaps.Users,
            lookup,
            Partial,
            Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 0), (report.Status, report.Errors.Count));
    }

    private static TabularMatch<UserDto, User> EmailMatch(
        IEqualityComparer<string>? comparer = null
    ) => TabularMatch
        .For<UserDto, User>(TestMaps.Users)
        .Part(dto => dto.Email, user => user.Email, comparer)
        .UseUniqueKey()
        .Build();
}
