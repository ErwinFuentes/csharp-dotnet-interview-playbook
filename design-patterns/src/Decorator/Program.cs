using DesignPatterns.Decorator;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

var services = new ServiceCollection();
services.AddLogging(logging => logging.AddSimpleConsole(o => o.SingleLine = true));
services.AddMemoryCache();

// Register the decorator chain: Logging -> Caching -> InMemory.
// Consumers only ask for IOrderRepository and don't know decorators exist.
// (Libraries such as Scrutor offer services.Decorate<IOrderRepository, CachingOrderRepository>().)
services.AddSingleton<InMemoryOrderRepository>();
services.AddSingleton<IOrderRepository>(sp =>
    new LoggingOrderRepository(
        new CachingOrderRepository(
            sp.GetRequiredService<InMemoryOrderRepository>(),
            sp.GetRequiredService<IMemoryCache>()),
        sp.GetRequiredService<ILogger<LoggingOrderRepository>>()));

// Disposing the provider at the end flushes the console logger.
await using var provider = services.BuildServiceProvider();
var repository = provider.GetRequiredService<IOrderRepository>();

var order = new Order(Guid.NewGuid(), "Ana", 120.00m);
await repository.AddAsync(order);

await repository.GetByIdAsync(order.Id); // cache miss: goes to the "database" (~50 ms)
await repository.GetByIdAsync(order.Id); // cache hit: ~0 ms
