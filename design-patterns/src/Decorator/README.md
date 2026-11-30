# Decorator

> Add behavior to an object by wrapping it in another object that implements the same interface, without changing the original class.

**Scenario:** an order repository needs logging and caching, but the data-access code should stay focused on data access.

```bash
dotnet run --project src/Decorator
```

The output shows the first read taking ~50 ms (simulated database) and the second ~0 ms (cache hit).

## The problem

[`Before/OrderRepositoryBefore.cs`](Before/OrderRepositoryBefore.cs) mixes data access, caching, and logging in one class. You can't disable caching, test data access without logging, or reuse the caching logic for another repository.

## The solution

| Role | Class |
|---|---|
| Component interface | `IOrderRepository` |
| Concrete component | `InMemoryOrderRepository`: data access only |
| Decorators | `CachingOrderRepository`, `LoggingOrderRepository` |

Each decorator **implements** `IOrderRepository` and **wraps** another `IOrderRepository`:

```csharp
public class CachingOrderRepository(IOrderRepository inner, IMemoryCache cache) : IOrderRepository
{
    public async Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        if (cache.TryGetValue(Key(id), out Order? cached))
            return cached;

        var order = await inner.GetByIdAsync(id, ct);
        if (order is not null)
            cache.Set(Key(id), order, CacheDuration);
        return order;
    }
    // AddAsync forwards to inner, then invalidates the cache entry
}
```

They're composed when registering in DI, so consumers only see `IOrderRepository`:

```csharp
services.AddSingleton<InMemoryOrderRepository>();
services.AddSingleton<IOrderRepository>(sp =>
    new LoggingOrderRepository(
        new CachingOrderRepository(
            sp.GetRequiredService<InMemoryOrderRepository>(),
            sp.GetRequiredService<IMemoryCache>()),
        sp.GetRequiredService<ILogger<LoggingOrderRepository>>()));
```

The [Scrutor](https://github.com/khellang/Scrutor) library shortens this to `services.Decorate<IOrderRepository, CachingOrderRepository>()`.

### Order matters

`Logging → Caching → Database` logs every call, including cache hits. `Caching → Logging → Database` logs only real database calls. Both are valid; choose deliberately.

### Watch the lifetimes

In this demo everything is a singleton. A real EF Core repository is **scoped** (it uses `DbContext`), so its decorators must be scoped too. Registering a singleton decorator around a scoped repository creates a **captive dependency** (see the DI question in [senior-dotnet.md](../../../interview-questions/senior-dotnet.md)).

## Where .NET uses it

- **Streams**: `BufferedStream`, `GZipStream`, and `CryptoStream` wrap another `Stream` and add behavior.
- **`DelegatingHandler`**: `HttpClient` handlers wrap each other to add logging, retries, and auth headers.
- **`Microsoft.Extensions.AI`**: `.UseDistributedCache().UseOpenTelemetry()` wraps an `IChatClient` in decorators (see [ai-for-dotnet.md](../../../interview-questions/ai-for-dotnet.md)).

## When NOT to use it

- The cross-cutting concern applies to *every* HTTP request. ASP.NET Core **middleware** or **filters** are a better fit.
- The interface is large. Every decorator must implement every member, even ones it just forwards.
- Deep stacks of decorators make debugging and stack traces harder to follow.

## Interview questions

**Decorator vs inheritance: why not subclass `InMemoryOrderRepository`?**
Inheritance is fixed at compile time and combinations explode (`CachedLoggedRepository`, `LoggedRepository`, `CachedRepository`...). Decorators are composed at runtime, combine freely, and work with any implementation of the interface. This is "favor composition over inheritance".

**Decorator vs Proxy vs Adapter?**
- **Decorator**: same interface, *adds* behavior.
- **Proxy**: same interface, *controls access* (lazy loading, remote calls, permissions). EF Core lazy-loading proxies are an example.
- **Adapter**: *different* interface, translates one API into another.

**How does this relate to the Open/Closed and Single Responsibility principles?**
Logging and caching were added without modifying `InMemoryOrderRepository` (Open/Closed), and each class now has one reason to change (Single Responsibility).

**What's tricky about a caching decorator?**
Invalidation on writes, not caching "not found" results, cache key design, the memory limits of an in-process cache, and stale data across multiple instances. In a multi-instance deployment, use a distributed cache (Redis) or accept short TTLs.
