namespace DesignPatterns.RepositoryUnitOfWork;

public class Product
{
    public int Id { get; set; }
    public required string Sku { get; set; }
    public required string Name { get; set; }
    public decimal Price { get; set; }
    public int Stock { get; set; }

    /// <summary>SQL Server rowversion: EF Core uses it for optimistic concurrency.</summary>
    public byte[] RowVersion { get; set; } = [];

    public void ReserveStock(int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        if (quantity > Stock)
            throw new InsufficientStockException(Sku, requested: quantity, available: Stock);

        Stock -= quantity;
    }
}

public class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string CustomerEmail { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<OrderLine> Lines { get; set; } = [];

    public decimal Total => Lines.Sum(l => l.Quantity * l.UnitPrice);
}

public class OrderLine
{
    public int Id { get; set; }
    public required string Sku { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public record OrderItemRequest(string Sku, int Quantity);

public class InsufficientStockException(string sku, int requested, int available)
    : Exception($"Not enough stock for {sku}: requested {requested}, available {available}.");

public class UnknownProductException(string sku) : Exception($"Product {sku} does not exist.");
