namespace DesignPatterns.ChainOfResponsibility;

public record OrderLine(string Sku, int Quantity, decimal UnitPrice);

public record Customer(string Id, bool IsNew, decimal CreditLimit, decimal OutstandingBalance);

public record Order(Customer Customer, IReadOnlyList<OrderLine> Lines)
{
    public decimal Total => Lines.Sum(l => l.Quantity * l.UnitPrice);
}

public record CheckResult(bool IsApproved, string? FailedCheck = null, string? Reason = null)
{
    public static CheckResult Approved { get; } = new(true);

    public static CheckResult Rejected(string check, string reason) => new(false, check, reason);
}

/// <summary>Travels through the chain; also records which checks ran (useful for the demo and tests).</summary>
public class OrderCheckContext(Order order, CancellationToken cancellationToken = default)
{
    public Order Order { get; } = order;
    public CancellationToken CancellationToken { get; } = cancellationToken;
    public List<string> ExecutedChecks { get; } = [];
}
