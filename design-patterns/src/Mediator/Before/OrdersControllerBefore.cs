using System.Diagnostics;

namespace DesignPatterns.Mediator.Before;

/// <summary>
/// The code smell: a "fat controller". Every action mixes validation, logging,
/// and business logic, and the controller depends on everything any action needs.
/// Logging and validation are copy-pasted into each new action, and the business
/// logic can't be reused from a background job or message consumer.
/// </summary>
public class OrdersControllerBefore(OrderStore store, TimeProvider time, TextWriter log)
{
    public Guid PlaceOrder(string customerEmail, List<OrderLineDto> lines)
    {
        var stopwatch = Stopwatch.StartNew();

        if (!customerEmail.Contains('@'))
            throw new ArgumentException("Customer email is invalid.");
        if (lines.Count == 0)
            throw new ArgumentException("An order needs at least one line.");

        var order = new StoredOrder(Guid.NewGuid(), customerEmail, lines, time.GetUtcNow());
        store.Add(order);

        log.WriteLine($"PlaceOrder handled in {stopwatch.ElapsedMilliseconds} ms");
        return order.Id;
    }

    public decimal? GetOrderTotal(Guid id)
    {
        var stopwatch = Stopwatch.StartNew();

        var order = store.Find(id);
        var total = order?.Lines.Sum(l => l.Quantity * l.UnitPrice);

        log.WriteLine($"GetOrderTotal handled in {stopwatch.ElapsedMilliseconds} ms"); // duplicated again
        return total;
    }
}
