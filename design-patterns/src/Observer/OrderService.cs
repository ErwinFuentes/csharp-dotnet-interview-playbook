namespace DesignPatterns.Observer;

public record OrderLine(string Sku, int Quantity, decimal UnitPrice);

public record Order(Guid Id, string CustomerEmail, IReadOnlyList<OrderLine> Lines)
{
    public decimal Total => Lines.Sum(l => l.Quantity * l.UnitPrice);
}

/// <summary>The observer: anything that wants to react when an order is placed.</summary>
public interface IOrderPlacedObserver
{
    void OnOrderPlaced(Order order);
}

/// <summary>
/// The subject: it places orders and notifies observers, without knowing
/// what any of them do. New reactions are added by subscribing, not by
/// editing this class.
/// </summary>
public class OrderService(TextWriter? errorLog = null)
{
    private readonly List<IOrderPlacedObserver> _observers = [];
    private readonly Lock _gate = new();
    private readonly TextWriter _errorLog = errorLog ?? Console.Error;

    /// <summary>Subscribes an observer. Dispose the returned token to unsubscribe.</summary>
    public IDisposable Subscribe(IOrderPlacedObserver observer)
    {
        lock (_gate)
            _observers.Add(observer);

        return new Unsubscriber(this, observer);
    }

    public Order PlaceOrder(string customerEmail, IReadOnlyList<OrderLine> lines)
    {
        var order = new Order(Guid.NewGuid(), customerEmail, lines);
        // ... persist the order here ...

        Notify(order);
        return order;
    }

    private void Notify(Order order)
    {
        // Snapshot so observers can (un)subscribe while we iterate.
        IOrderPlacedObserver[] snapshot;
        lock (_gate)
            snapshot = [.. _observers];

        foreach (var observer in snapshot)
        {
            // Isolate failures: one broken observer must not stop the others,
            // and must not fail an order that was already placed.
            try
            {
                observer.OnOrderPlaced(order);
            }
            catch (Exception ex)
            {
                _errorLog.WriteLine($"{observer.GetType().Name} failed for order {order.Id}: {ex.Message}");
            }
        }
    }

    private sealed class Unsubscriber(OrderService service, IOrderPlacedObserver observer) : IDisposable
    {
        public void Dispose()
        {
            lock (service._gate)
                service._observers.Remove(observer);
        }
    }
}
