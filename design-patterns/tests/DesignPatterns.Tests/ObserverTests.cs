using DesignPatterns.Observer;

namespace DesignPatterns.Tests;

public class ObserverTests
{
    private static readonly OrderLine[] Lines = [new("BOOK-001", 2, 25m), new("MUG-007", 1, 10m)];

    private readonly OrderService _service = new(errorLog: TextWriter.Null);

    [Fact]
    public void All_subscribed_observers_are_notified()
    {
        var inventory = new InventoryObserver();
        var email = new EmailObserver();
        var analytics = new AnalyticsObserver();
        _service.Subscribe(inventory);
        _service.Subscribe(email);
        _service.Subscribe(analytics);

        _service.PlaceOrder("ana@example.com", Lines);

        Assert.Equal(2, inventory.Reserved["BOOK-001"]);
        Assert.Equal("ana@example.com", Assert.Single(email.Sent));
        Assert.Equal(60m, analytics.Revenue);
    }

    [Fact]
    public void Unsubscribed_observer_is_not_notified()
    {
        var analytics = new AnalyticsObserver();
        var subscription = _service.Subscribe(analytics);

        subscription.Dispose();
        _service.PlaceOrder("ana@example.com", Lines);

        Assert.Equal(0, analytics.OrderCount);
    }

    [Fact]
    public void A_failing_observer_does_not_stop_the_others_or_the_order()
    {
        var errors = new StringWriter();
        var service = new OrderService(errors);
        var analytics = new AnalyticsObserver();
        service.Subscribe(new ThrowingObserver());
        service.Subscribe(analytics);

        var order = service.PlaceOrder("ana@example.com", Lines);

        Assert.NotEqual(Guid.Empty, order.Id);
        Assert.Equal(1, analytics.OrderCount);
        Assert.Contains(nameof(ThrowingObserver), errors.ToString());
    }

    private class ThrowingObserver : IOrderPlacedObserver
    {
        public void OnOrderPlaced(Order order) => throw new InvalidOperationException("SMTP server down");
    }
}
