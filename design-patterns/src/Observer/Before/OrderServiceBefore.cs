namespace DesignPatterns.Observer.Before;

/// <summary>
/// The code smell: the order service calls every downstream concern directly.
/// It depends on all of them, must change whenever a new reaction is added
/// (loyalty points, fraud checks...), and an email failure fails the order.
/// </summary>
public class OrderServiceBefore(InventoryObserver inventory, EmailObserver email, AnalyticsObserver analytics)
{
    public Order PlaceOrder(string customerEmail, IReadOnlyList<OrderLine> lines)
    {
        var order = new Order(Guid.NewGuid(), customerEmail, lines);

        inventory.OnOrderPlaced(order);
        email.OnOrderPlaced(order);      // if this throws, analytics never runs
        analytics.OnOrderPlaced(order);

        return order;
    }
}
