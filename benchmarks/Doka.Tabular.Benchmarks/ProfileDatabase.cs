using Doka.Tabular.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Doka.Tabular.Benchmarks;

/// <summary>
/// A SQLite database in a unique temporary file with pooling off, so the file can be deleted after the connections
/// close; every measured import writes into a new one.
/// </summary>
public sealed class ProfileDatabase : IDbContextFactory<ProfileContext>, IDisposable
{
    private readonly DbContextOptions<ProfileContext> _options;
    private readonly string _path;

    private ProfileDatabase(
        string path
    )
    {
        _path = path;
        _options = new DbContextOptionsBuilder<ProfileContext>().UseSqlite(
                new SqliteConnectionStringBuilder
                {
                    DataSource = path,
                    Pooling = false,
                }.ConnectionString)
            .Options;
    }

    public ProfileContext CreateDbContext() => new(_options);

    public void Dispose()
    {
        string[] files = [_path, _path + "-wal", _path + "-shm", _path + "-journal"];
        foreach (var file in files)
        {
            File.Delete(file);
        }
    }

    public static ProfileDatabase Create()
    {
        var database = new ProfileDatabase(Path.Combine(Path.GetTempPath(), $"tabular-profile-{Guid.NewGuid():N}.db"));
        using var context = database.CreateDbContext();
        context.Database.EnsureCreated();

        return database;
    }

    /// <summary>The target of the standard records.</summary>
    public TabularWriteTarget<ProfileRow> Target() => TabularDatabase
        .ForFactory(this)
        .PrepareInsert<ProfileRow, ProfileEntity>(set: context => context.Entries, create: ProfileEntity.From);

    public int Count()
    {
        using var context = CreateDbContext();

        return context.Entries.Count();
    }
}
