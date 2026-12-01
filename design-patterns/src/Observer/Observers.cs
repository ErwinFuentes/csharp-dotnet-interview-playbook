namespace DesignPatterns.Observer;

public class InventoryObserver : IOrderPlacedObserver
{
    private readonly Dictionary<string, int> _reserved = [];

    public IReadOnlyDictionary<string, int> Reserved => _reserved;

    public void OnOrderPlaced(Order order)
    {
        foreach (var line in order.Lines)
            _reserved[line.Sku] = _reserved.GetValueOrDefault(line.Sku) + line.Quantity;

        Console.WriteLine($"  [Inventory] reserved {order.Lines.Sum(l => l.Quantity)} item(s)");
    }
}

public class EmailObserver : IOrderPlacedObserver
{
    private readonly List<string> _sent = [];

    public IReadOnlyList<string> Sent => _sent;

    public void OnOrderPlaced(Order order)
    {
        _sent.Add(order.CustomerEmail);
        Console.WriteLine($"  [Email] confirmation sent to {order.CustomerEmail}");
    }
}

public class AnalyticsObserver : IOrderPlacedObserver
{
    public int OrderCount { get; private set; }

    public decimal Revenue { get; private set; }

    public void OnOrderPlaced(Order order)
    {
        OrderCount++;
        Revenue += order.Total;
        Console.WriteLine($"  [Analytics] orders={OrderCount} revenue={Revenue:0.00}");
    }
}
