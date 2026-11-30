using DesignPatterns.Decorator;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace DesignPatterns.Tests;

public class DecoratorTests
{
    private readonly CountingRepository _inner = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    [Fact]
    public async Task Caching_decorator_reads_the_inner_repository_only_once()
    {
        var order = new Order(Guid.NewGuid(), "Ana", 50m);
        await _inner.AddAsync(order);
        var repository = new CachingOrderRepository(_inner, _cache);

        var first = await repository.GetByIdAsync(order.Id);
        var second = await repository.GetByIdAsync(order.Id);

        Assert.Equal(order, first);
        Assert.Equal(order, second);
        Assert.Equal(1, _inner.Reads);
    }

    [Fact]
    public async Task Caching_decorator_does_not_cache_missing_orders()
    {
        var repository = new CachingOrderRepository(_inner, _cache);
        var id = Guid.NewGuid();

        Assert.Null(await repository.GetByIdAsync(id));
        await repository.AddAsync(new Order(id, "Ana", 50m));

        Assert.NotNull(await repository.GetByIdAsync(id));
    }

    [Fact]
    public async Task Caching_decorator_invalidates_on_write()
    {
        var repository = new CachingOrderRepository(_inner, _cache);
        var id = Guid.NewGuid();
        await repository.AddAsync(new Order(id, "Ana", 50m));
        await repository.GetByIdAsync(id); // cached

        await repository.AddAsync(new Order(id, "Ana", 75m));

        Assert.Equal(75m, (await repository.GetByIdAsync(id))!.Total);
    }

    [Fact]
    public async Task Decorators_can_be_stacked_and_are_transparent_to_callers()
    {
        IOrderRepository repository = new LoggingOrderRepository(
            new CachingOrderRepository(_inner, _cache),
            NullLogger<LoggingOrderRepository>.Instance);
        var order = new Order(Guid.NewGuid(), "Ana", 50m);

        await repository.AddAsync(order);
        var loaded = await repository.GetByIdAsync(order.Id);

        Assert.Equal(order, loaded);
    }

    /// <summary>Test double that counts reads, so we can prove the cache works.</summary>
    private class CountingRepository : IOrderRepository
    {
        private readonly Dictionary<Guid, Order> _orders = [];

        public int Reads { get; private set; }

        public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default)
        {
            Reads++;
            return Task.FromResult(_orders.GetValueOrDefault(id));
        }

        public Task AddAsync(Order order, CancellationToken ct = default)
        {
            _orders[order.Id] = order;
            return Task.CompletedTask;
        }
    }
}
