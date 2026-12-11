namespace Doka.Tabular.Benchmarks.Tests;

/// <summary>The EF Core import of every storage profile stores every record with either strategy.</summary>
public sealed class ProfileEfImportTests
{
    [Theory]
    [MemberData(nameof(ProfileRuns.StorageStrategies), MemberType = typeof(ProfileRuns))]
    public async Task ImportIntoAsync_EfProfile_StoresEveryRecord(
        string id,
        ImportStrategy strategy
    )
    {
        // Arrange
        var run = await ProfileRun.PrepareAsync(ProfileRuns.Profile(id), cancellationToken: ProfileRuns.Token);
        using var database = ProfileDatabase.Create();

        // Act
        var outcome = await run.ImportIntoAsync(database.Target(), strategy, ProfileRuns.Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, (long)run.Profile.Rows), (outcome.Status, outcome.RowsRead));
        Assert.Equal(run.Profile.Rows, database.Count());
    }
}
