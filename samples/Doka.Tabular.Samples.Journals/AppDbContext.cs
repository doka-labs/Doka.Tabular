namespace Doka.Tabular.Samples.Journals;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(
        DbContextOptions<AppDbContext> options
    ) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder
    )
    {
        modelBuilder
            .Entity<Customer>()
            .HasIndex(customer => customer.Number)
            .IsUnique();

        modelBuilder
            .Entity<Customer>()
            .Property(customer => customer.Name)
            .HasMaxLength(80);
    }
}
