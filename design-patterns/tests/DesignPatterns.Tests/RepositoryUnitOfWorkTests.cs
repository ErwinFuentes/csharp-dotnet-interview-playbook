using DesignPatterns.RepositoryUnitOfWork;
using DesignPatterns.RepositoryUnitOfWork.Before;
using Microsoft.EntityFrameworkCore;

namespace DesignPatterns.Tests;

/// <summary>
/// Integration tests against a real SQL Server (LocalDB by default; override with the
/// DESIGNPATTERNS_SQLSERVER environment variable). Each test gets its own database,
/// dropped afterwards. Skip them with: dotnet test --filter "Category!=SqlServer"
/// </summary>
[Trait("Category", "SqlServer")]
public class RepositoryUnitOfWorkTests : IAsyncLifetime
{
    private readonly DbContextOptions<OrdersDbContext> _options = new DbContextOptionsBuilder<OrdersDbContext>()
        .UseSqlServer(Database.GetConnectionString($"DesignPatterns_Tests_{Guid.NewGuid():N}"))
        .Options;

    public async Task InitializeAsync()
    {
        await using var db = NewContext();
        await db.Database.EnsureCreatedAsync();
        await Database.SeedAsync(db);
    }

    public async Task DisposeAsync()
    {
        await using var db = NewContext();
        await db.Database.EnsureDeletedAsync();
    }

    [Fact]
    public async Task Placing_an_order_saves_the_order_and_reserves_stock_together()
    {
        Guid orderId;
        await using (var db = NewContext())
        {
            var order = await NewService(db).PlaceOrderAsync("ana@example.com",
                [new("BOOK-001", 2), new("MUG-007", 1)]);
            orderId = order.Id;
        }

        await using var verify = NewContext();
        var saved = await new OrderRepository(verify).GetByIdAsync(orderId);
        Assert.NotNull(saved);
        Assert.Equal(2, saved.Lines.Count);
        Assert.Equal(62.50m, saved.Total);
        Assert.Equal(8, await StockAsync(verify, "BOOK-001"));
        Assert.Equal(4, await StockAsync(verify, "MUG-007"));
    }

    [Fact]
    public async Task A_failed_order_changes_nothing()
    {
        await using (var db = NewContext())
        {
            await Assert.ThrowsAsync<InsufficientStockException>(() => NewService(db).PlaceOrderAsync(
                "ana@example.com", [new("BOOK-001", 1), new("LAMP-042", 5)]));
        }

        await using var verify = NewContext();
        Assert.Equal(10, await StockAsync(verify, "BOOK-001")); // not reserved
        Assert.Equal(0, await verify.Orders.CountAsync());
    }

    [Fact]
    public async Task An_unknown_product_changes_nothing()
    {
        await using (var db = NewContext())
        {
            await Assert.ThrowsAsync<UnknownProductException>(() => NewService(db).PlaceOrderAsync(
                "ana@example.com", [new("BOOK-001", 1), new("NOPE-999", 1)]));
        }

        await using var verify = NewContext();
        Assert.Equal(10, await StockAsync(verify, "BOOK-001"));
    }

    [Fact]
    public async Task An_order_without_items_is_rejected()
    {
        await using (var db = NewContext())
        {
            await Assert.ThrowsAsync<ArgumentException>(() => NewService(db).PlaceOrderAsync("ana@example.com", []));
        }

        await using var verify = NewContext();
        Assert.Equal(0, await verify.Orders.CountAsync());
    }

    [Fact]
    public async Task Repositories_only_stage_changes_until_the_unit_of_work_commits()
    {
        await using var db = NewContext();
        var order = new Order { CustomerEmail = "ana@example.com", Lines = [new() { Sku = "BOOK-001", Quantity = 1 }] };

        new OrderRepository(db).Add(order);
        await using (var other = NewContext())
            Assert.Equal(0, await other.Orders.CountAsync()); // not saved yet

        await ((IUnitOfWork)db).SaveChangesAsync();
        await using (var other = NewContext())
            Assert.Equal(1, await other.Orders.CountAsync());
    }

    [Fact]
    public async Task RowVersion_prevents_selling_the_last_item_twice()
    {
        await using var dbA = NewContext();
        await using var dbB = NewContext();
        var lampA = await dbA.Products.SingleAsync(p => p.Sku == "LAMP-042");
        var lampB = await dbB.Products.SingleAsync(p => p.Sku == "LAMP-042");

        lampA.ReserveStock(1);
        lampB.ReserveStock(1);
        await dbA.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync());
    }

    [Fact]
    public async Task Before_version_without_unit_of_work_leaves_inconsistent_data()
    {
        await using (var db = NewContext())
        {
            await Assert.ThrowsAsync<InsufficientStockException>(() => new PlaceOrderServiceBefore(db)
                .PlaceOrderAsync("ana@example.com", [new("BOOK-001", 1), new("LAMP-042", 5)]));
        }

        await using var verify = NewContext();
        Assert.Equal(9, await StockAsync(verify, "BOOK-001")); // stock lost for an order that doesn't exist
        Assert.Equal(0, await verify.Orders.CountAsync());
    }

    private OrdersDbContext NewContext() => new(_options);

    private static PlaceOrderService NewService(OrdersDbContext db) =>
        new(new ProductRepository(db), new OrderRepository(db), db, TimeProvider.System);

    private static Task<int> StockAsync(OrdersDbContext db, string sku) =>
        db.Products.Where(p => p.Sku == sku).Select(p => p.Stock).SingleAsync();
}
