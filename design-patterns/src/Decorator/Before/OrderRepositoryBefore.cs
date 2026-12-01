using System.Diagnostics;

namespace DesignPatterns.Decorator.Before;

/// <summary>
/// The code smell: data access, caching, and logging are tangled in one class.
/// You can't turn caching off, test data access without logging, or reuse
/// the caching logic for another repository.
/// </summary>
public class OrderRepositoryBefore
{
    private readonly Dictionary<Guid, Order> _database = new();
    private readonly Dictionary<Guid, Order> _cache = new();

    public Order? GetById(Guid id)
    {
        var stopwatch = Stopwatch.StartNew();

        if (!_cache.TryGetValue(id, out var order))
        {
            Thread.Sleep(50); // pretend database call
            if (_database.TryGetValue(id, out order))
                _cache[id] = order;
        }

        Console.WriteLine($"GetById {id} took {stopwatch.ElapsedMilliseconds} ms");
        return order;
    }
}
