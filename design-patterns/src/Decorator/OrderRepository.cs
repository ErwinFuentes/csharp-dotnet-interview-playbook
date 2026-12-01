using System.Collections.Concurrent;

namespace DesignPatterns.Decorator;

public record Order(Guid Id, string CustomerName, decimal Total);

/// <summary>The component interface that both the real repository and every decorator implement.</summary>
public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task AddAsync(Order order, CancellationToken ct = default);
}

/// <summary>
/// The concrete component: plain data access with no logging or caching.
/// The delay simulates a database round trip.
/// </summary>
public class InMemoryOrderRepository : IOrderRepository
{
    private readonly ConcurrentDictionary<Guid, Order> _orders = new();

    public static readonly TimeSpan SimulatedLatency = TimeSpan.FromMilliseconds(50);

    public async Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        await Task.Delay(SimulatedLatency, ct);
        return _orders.GetValueOrDefault(id);
    }

    public async Task AddAsync(Order order, CancellationToken ct = default)
    {
        await Task.Delay(SimulatedLatency, ct);
        _orders[order.Id] = order;
    }
}
