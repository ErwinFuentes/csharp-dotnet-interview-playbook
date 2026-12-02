using DesignPatterns.RepositoryUnitOfWork;
using DesignPatterns.RepositoryUnitOfWork.Before;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

var connectionString = Database.GetConnectionString("DesignPatterns_Orders");

var services = new ServiceCollection();
services.AddSingleton(TimeProvider.System);
services.AddDbContext<OrdersDbContext>(options => options.UseSqlServer(connectionString));
services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<OrdersDbContext>()); // same instance per scope
services.AddScoped<IProductRepository, ProductRepository>();
services.AddScoped<IOrderRepository, OrderRepository>();
services.AddScoped<PlaceOrderService>();

await using var provider = services.BuildServiceProvider(validateScopes: true);

// Recreate the demo database on every run. In a real app you'd use EF Core migrations.
Console.WriteLine($"Database: {new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString).DataSource} / DesignPatterns_Orders");
await using (var scope = provider.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
    await db.Database.EnsureDeletedAsync();
    await db.Database.EnsureCreatedAsync();
    await Database.SeedAsync(db);
}
await PrintStockAsync("Initial stock");

// Each "request" gets its own scope, so its own DbContext (= its own Unit of Work).
async Task<Order> PlaceOrderAsync(params OrderItemRequest[] items)
{
    await using var scope = provider.CreateAsyncScope();
    var service = scope.ServiceProvider.GetRequiredService<PlaceOrderService>();
    return await service.PlaceOrderAsync("ana@example.com", items);
}

// 1. A successful order: stock and order are saved together.
var order = await PlaceOrderAsync(new("BOOK-001", 2), new("MUG-007", 1));
Console.WriteLine($"Order placed: {order.Lines.Count} lines, total {order.Total:0.00}");
await PrintStockAsync("After order");

// 2. A failing order with Unit of Work: the books are NOT taken, because nothing was committed.
try
{
    await PlaceOrderAsync(new("BOOK-001", 1), new("LAMP-042", 5));
}
catch (InsufficientStockException ex)
{
    Console.WriteLine($"With Unit of Work, order failed: {ex.Message}");
}
await PrintStockAsync("After failed order (no change)");

// 3. The same failing order WITHOUT a Unit of Work: the book stock is lost.
try
{
    await using var scope = provider.CreateAsyncScope();
    var before = new PlaceOrderServiceBefore(scope.ServiceProvider.GetRequiredService<OrdersDbContext>());
    await before.PlaceOrderAsync("ana@example.com", [new("BOOK-001", 1), new("LAMP-042", 5)]);
}
catch (InsufficientStockException ex)
{
    Console.WriteLine($"Without Unit of Work, order failed: {ex.Message}");
}
await PrintStockAsync("After failed 'Before' order (BOOK-001 lost 1 unit!)");

// 4. Optimistic concurrency: two requests try to buy the last lamp at the same time.
await using (var scopeA = provider.CreateAsyncScope())
await using (var scopeB = provider.CreateAsyncScope())
{
    var dbA = scopeA.ServiceProvider.GetRequiredService<OrdersDbContext>();
    var dbB = scopeB.ServiceProvider.GetRequiredService<OrdersDbContext>();

    var lampA = await dbA.Products.SingleAsync(p => p.Sku == "LAMP-042");
    var lampB = await dbB.Products.SingleAsync(p => p.Sku == "LAMP-042"); // both read Stock = 1

    lampA.ReserveStock(1);
    lampB.ReserveStock(1);

    await dbA.SaveChangesAsync(); // first one wins
    try
    {
        await dbB.SaveChangesAsync(); // RowVersion changed since B read it
    }
    catch (DbUpdateConcurrencyException)
    {
        Console.WriteLine("Concurrency: second buyer rejected, the last lamp was not sold twice.");
    }
}
await PrintStockAsync("Final stock");

async Task PrintStockAsync(string title)
{
    await using var scope = provider.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
    var stock = await db.Products.AsNoTracking().OrderBy(p => p.Sku).Select(p => $"{p.Sku}={p.Stock}").ToListAsync();
    Console.WriteLine($"  {title}: {string.Join(", ", stock)}");
}
