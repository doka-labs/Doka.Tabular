using Doka.Tabular.EntityFrameworkCore.PostgreSql.Tests;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(PostgreSqlServer))]

namespace Doka.Tabular.EntityFrameworkCore.PostgreSql.Tests;

/// <summary>
/// One PostgreSQL container for the test assembly; every test case gets its own database. The target is a service of
/// docker/compose.yml, PostgreSQL 19 by default, changed with DOKA_TABULAR_POSTGRES_TARGET.
/// </summary>
public sealed class PostgreSqlServer : ITestDatabaseProvider, IAsyncLifetime
{
    private const string DefaultTarget = "postgres19";

    private PostgreSqlContainer? _container;
    private int _major;

    public async ValueTask InitializeAsync()
    {
        var target = Environment.GetEnvironmentVariable("DOKA_TABULAR_POSTGRES_TARGET") is { Length: > 0 } value
            ? value
            : DefaultTarget;

        var image = DatabaseImages.Get(target);
        _major = DatabaseImages.VersionOf(image)
            .Major;

        _container = new PostgreSqlBuilder(image).Build();
        await _container.StartAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    public bool SupportsConcurrentWriters => true;

    public async Task<TestDatabase> CreateAsync(
        CancellationToken cancellationToken
    )
    {
        var connection =
            new NpgsqlConnectionStringBuilder(_container!.GetConnectionString())
            {
                Database = $"tabular_{Guid.NewGuid():N}",
            }.ConnectionString;

        // WHY: Npgsql translates for the server version it assumes, PostgreSQL 16 by default since EF Core 11, and an
        // application on PostgreSQL 15 must name its version; the tests run the SQL of the configured target.
        // https://www.npgsql.org/efcore/release-notes/11.0.html
        var options = new DbContextOptionsBuilder<TabularTestContext>()
            .UseNpgsql(connection, npgsql => npgsql.SetPostgresVersion(_major, 0))
            .UseTabularJournal()
            .Options;

        var database = new ServerDatabase(new OptionsContextFactory(options));
        await using var context = await database.Factory.CreateDbContextAsync(cancellationToken);
        await context.Database.EnsureCreatedAsync(cancellationToken);

        return database;
    }
}

public sealed class PostgreSqlImportTests : ImportSpecification
{
    public PostgreSqlImportTests(
        PostgreSqlServer server
    ) : base(server) { }
}

public sealed class PostgreSqlMultiTargetTests : MultiTargetSpecification
{
    public PostgreSqlMultiTargetTests(
        PostgreSqlServer server
    ) : base(server) { }
}

public sealed class PostgreSqlJournalTests : JournalSpecification
{
    public PostgreSqlJournalTests(
        PostgreSqlServer server
    ) : base(server) { }
}

public sealed class PostgreSqlExportTests : ExportSpecification
{
    public PostgreSqlExportTests(
        PostgreSqlServer server
    ) : base(server) { }
}
