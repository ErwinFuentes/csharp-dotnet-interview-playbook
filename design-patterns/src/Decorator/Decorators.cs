using System.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace DesignPatterns.Decorator;

/// <summary>
/// Decorator that adds caching. It implements IOrderRepository, wraps another
/// IOrderRepository, and only adds behavior around the calls it forwards.
/// </summary>
public class CachingOrderRepository(IOrderRepository inner, IMemoryCache cache) : IOrderRepository
{
    public static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    private static string Key(Guid id) => $"order:{id}";

    public async Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        if (cache.TryGetValue(Key(id), out Order? cached))
            return cached;

        var order = await inner.GetByIdAsync(id, ct);

        // Only cache hits; caching "not found" would hide orders added later by other instances.
        if (order is not null)
            cache.Set(Key(id), order, CacheDuration);

        return order;
    }

    public async Task AddAsync(Order order, CancellationToken ct = default)
    {
        await inner.AddAsync(order, ct);
        cache.Remove(Key(order.Id)); // invalidate so the next read sees the new data
    }
}

/// <summary>Decorator that adds logging and timing.</summary>
public class LoggingOrderRepository(IOrderRepository inner, ILogger<LoggingOrderRepository> logger) : IOrderRepository
{
    public async Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var order = await inner.GetByIdAsync(id, ct);

        logger.LogInformation("GetById {OrderId} found={Found} in {ElapsedMs} ms",
            id, order is not null, stopwatch.ElapsedMilliseconds);

        return order;
    }

    public async Task AddAsync(Order order, CancellationToken ct = default)
    {
        var stopwatch = Stopwatch.StartNew();
        await inner.AddAsync(order, ct);

        logger.LogInformation("Add {OrderId} in {ElapsedMs} ms", order.Id, stopwatch.ElapsedMilliseconds);
    }
}
