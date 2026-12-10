namespace Doka.Tabular.Samples.MultiTarget;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(
        DbContextOptions<AppDbContext> options
    ) : base(options) { }

    public DbSet<User> Users => Set<User>();

    public DbSet<Address> Addresses => Set<Address>();

    public DbSet<UserAlias> Aliases => Set<UserAlias>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder
    )
    {
        modelBuilder
            .Entity<User>()
            .HasIndex(user => user.PersonnelNumber)
            .IsUnique();

        modelBuilder
            .Entity<User>()
            .Property(user => user.Name)
            .HasMaxLength(80);

        modelBuilder
            .Entity<Address>()
            .HasIndex(address => address.UserId)
            .IsUnique();

        modelBuilder
            .Entity<Address>()
            .Property(address => address.City)
            .HasMaxLength(60);

        modelBuilder
            .Entity<UserAlias>()
            .HasKey(alias => new
            {
                alias.TenantId,
                alias.ExternalId,
            });

        modelBuilder
            .Entity<UserAlias>()
            .Property(alias => alias.ExternalId)
            .HasMaxLength(40);
    }
}
