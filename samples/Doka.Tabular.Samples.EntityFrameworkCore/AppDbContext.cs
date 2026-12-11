namespace Doka.Tabular.Samples.EntityFrameworkCore;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(
        DbContextOptions<AppDbContext> options
    ) : base(options) { }

    public DbSet<User> Users => Set<User>();

    public DbSet<ImportRun> Runs => Set<ImportRun>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder
    )
    {
        var users = modelBuilder.Entity<User>();
        users
            .HasIndex(user => user.PersonnelNumber)
            .IsUnique();

        users
            .HasIndex(user => user.Email)
            .IsUnique()
            .HasDatabaseName("IX_Users_Email");

        users
            .Property(user => user.Email)
            .HasMaxLength(120);

        users
            .Property(user => user.Name)
            .HasMaxLength(80);

        modelBuilder
            .Entity<ImportRun>()
            .Property(run => run.State)
            .HasMaxLength(20);
    }
}
