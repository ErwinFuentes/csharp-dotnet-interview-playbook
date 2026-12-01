namespace DesignPatterns.Strategy;

/// <summary>
/// The context: picks a strategy at runtime and delegates to it.
/// It receives every registered strategy (e.g. from DI as IEnumerable&lt;IPaymentStrategy&gt;),
/// so adding a payment method means adding a class, not editing this one.
/// </summary>
public class PaymentProcessor
{
    private readonly Dictionary<string, IPaymentStrategy> _strategies;

    public PaymentProcessor(IEnumerable<IPaymentStrategy> strategies)
    {
        _strategies = strategies.ToDictionary(s => s.Method, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyCollection<string> SupportedMethods => _strategies.Keys;

    public PaymentResult Process(Order order, string method)
    {
        if (!_strategies.TryGetValue(method, out var strategy))
            throw new NotSupportedException($"Payment method '{method}' is not supported.");

        return strategy.Pay(order);
    }
}
