namespace Doka.Tabular.Samples.MultiSheet;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(
        DbContextOptions<AppDbContext> options
    ) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Order> Orders => Set<Order>();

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

        modelBuilder
            .Entity<Order>()
            .HasIndex(order => order.Number)
            .IsUnique();

        modelBuilder
            .Entity<Order>()
            .Property(order => order.Total)
            .HasPrecision(18, 2);
    }
}
