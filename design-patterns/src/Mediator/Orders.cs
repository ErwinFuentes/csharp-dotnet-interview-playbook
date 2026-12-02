using System.Collections.Concurrent;

namespace DesignPatterns.Mediator;

public record OrderLineDto(string Sku, int Quantity, decimal UnitPrice);

public record StoredOrder(Guid Id, string CustomerEmail, IReadOnlyList<OrderLineDto> Lines, DateTimeOffset CreatedAt);

public class OrderStore
{
    private readonly ConcurrentDictionary<Guid, StoredOrder> _orders = new();

    public void Add(StoredOrder order) => _orders[order.Id] = order;

    public StoredOrder? Find(Guid id) => _orders.GetValueOrDefault(id);
}

// ---------------------------------------------------------------------------
// CQRS: commands change state, queries read it. Each is a small request type
// with exactly one handler. This file is a "vertical slice" of the Orders feature.
// ---------------------------------------------------------------------------

// --- Command: place an order ------------------------------------------------

public record PlaceOrderCommand(string CustomerEmail, IReadOnlyList<OrderLineDto> Lines) : IRequest<Guid>;

public class PlaceOrderHandler(OrderStore store, TimeProvider time) : IRequestHandler<PlaceOrderCommand, Guid>
{
    public Task<Guid> Handle(PlaceOrderCommand command, CancellationToken ct)
    {
        var order = new StoredOrder(Guid.NewGuid(), command.CustomerEmail, command.Lines, time.GetUtcNow());
        store.Add(order);
        return Task.FromResult(order.Id);
    }
}

public class PlaceOrderValidator : IValidator<PlaceOrderCommand>
{
    public IEnumerable<string> Validate(PlaceOrderCommand command)
    {
        if (!command.CustomerEmail.Contains('@'))
            yield return "Customer email is invalid.";
        if (command.Lines.Count == 0)
            yield return "An order needs at least one line.";
        if (command.Lines.Any(l => l.Quantity <= 0))
            yield return "Quantities must be positive.";
    }
}

// --- Query: get an order summary --------------------------------------------

public record OrderSummary(Guid Id, string CustomerEmail, int ItemCount, decimal Total);

public record GetOrderSummaryQuery(Guid OrderId) : IRequest<OrderSummary?>;

public class GetOrderSummaryHandler(OrderStore store) : IRequestHandler<GetOrderSummaryQuery, OrderSummary?>
{
    public Task<OrderSummary?> Handle(GetOrderSummaryQuery query, CancellationToken ct)
    {
        var order = store.Find(query.OrderId);

        var summary = order is null
            ? null
            : new OrderSummary(order.Id, order.CustomerEmail,
                order.Lines.Sum(l => l.Quantity), order.Lines.Sum(l => l.Quantity * l.UnitPrice));

        return Task.FromResult(summary);
    }
}
