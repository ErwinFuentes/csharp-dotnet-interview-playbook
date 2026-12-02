using Microsoft.EntityFrameworkCore;

namespace DesignPatterns.RepositoryUnitOfWork;

// ---------------------------------------------------------------------------
// Repositories: collection-like access to aggregates, expressed in domain terms.
// They expose the queries the domain needs (not IQueryable) and never call
// SaveChanges: committing is the Unit of Work's job.
// ---------------------------------------------------------------------------

public interface IProductRepository
{
    Task<List<Product>> GetBySkusAsync(IReadOnlyCollection<string> skus, CancellationToken ct = default);
}

public interface IOrderRepository
{
    void Add(Order order);

    Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default);
}

public class ProductRepository(OrdersDbContext db) : IProductRepository
{
    public Task<List<Product>> GetBySkusAsync(IReadOnlyCollection<string> skus, CancellationToken ct = default) =>
        db.Products.Where(p => skus.Contains(p.Sku)).ToListAsync(ct);
}

public class OrderRepository(OrdersDbContext db) : IOrderRepository
{
    public void Add(Order order) => db.Orders.Add(order);

    // The repository knows that an Order is always loaded with its lines (the whole aggregate).
    public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Orders.Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, ct);
}
