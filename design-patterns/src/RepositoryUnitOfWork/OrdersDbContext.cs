using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DesignPatterns.RepositoryUnitOfWork;

/// <summary>
/// The Unit of Work: one business transaction that is committed all at once.
/// Repositories only stage changes; nothing reaches the database until
/// SaveChangesAsync, which EF Core runs inside a single transaction.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// EF Core's DbContext already IS a Unit of Work (change tracking + SaveChanges),
/// so it simply implements our IUnitOfWork interface.
/// </summary>
public class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(product =>
        {
            product.HasIndex(p => p.Sku).IsUnique();
            product.Property(p => p.Sku).HasMaxLength(32);
            product.Property(p => p.Name).HasMaxLength(200);
            product.Property(p => p.Price).HasPrecision(18, 2);
            product.Property(p => p.RowVersion).IsRowVersion();
        });

        modelBuilder.Entity<Order>(order =>
        {
            order.Property(o => o.CustomerEmail).HasMaxLength(256);
            order.Ignore(o => o.Total);
            order.HasMany(o => o.Lines).WithOne().HasForeignKey("OrderId").OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrderLine>(line =>
        {
            line.Property(l => l.Sku).HasMaxLength(32);
            line.Property(l => l.UnitPrice).HasPrecision(18, 2);
        });
    }
}

public static class Database
{
    public const string ConnectionStringVariable = "DESIGNPATTERNS_SQLSERVER";

    /// <summary>
    /// LocalDB by default (installed with Visual Studio). Set the DESIGNPATTERNS_SQLSERVER
    /// environment variable to use another SQL Server instance, e.g. one in Docker.
    /// </summary>
    public static string GetConnectionString(string databaseName)
    {
        var baseConnectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable)
            ?? @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";

        return new SqlConnectionStringBuilder(baseConnectionString) { InitialCatalog = databaseName }.ConnectionString;
    }

    public static async Task SeedAsync(OrdersDbContext db, CancellationToken ct = default)
    {
        db.Products.AddRange(
            new Product { Sku = "BOOK-001", Name = "Clean Architecture", Price = 25.00m, Stock = 10 },
            new Product { Sku = "MUG-007", Name = "Coffee mug", Price = 12.50m, Stock = 5 },
            new Product { Sku = "LAMP-042", Name = "Desk lamp", Price = 40.00m, Stock = 1 });

        await db.SaveChangesAsync(ct);
    }
}
