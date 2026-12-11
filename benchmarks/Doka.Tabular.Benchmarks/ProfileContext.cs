using Microsoft.EntityFrameworkCore;

namespace Doka.Tabular.Benchmarks;

public sealed class ProfileContext : DbContext
{
    public ProfileContext(
        DbContextOptions<ProfileContext> options
    ) : base(options) { }

    public DbSet<ProfileEntity> Entries => Set<ProfileEntity>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder
    ) => modelBuilder
        .Entity<ProfileEntity>()
        .HasKey(entry => entry.RowId);
}
