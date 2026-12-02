namespace DesignPatterns.DependencyInjection.Before;

/// <summary>
/// The code smell: the service creates its own dependencies and reads the clock.
/// - It's tightly coupled to concrete classes: swapping the payment provider means editing it.
/// - It can't be unit tested: every test would charge the "real" gateway and send real emails.
/// - DateTime.UtcNow makes time-dependent logic impossible to test deterministically.
/// - Its dependencies are hidden: the constructor doesn't tell you what it needs.
/// </summary>
public class CheckoutServiceBefore
{
    private readonly DemoPaymentGateway _paymentGateway = new();
    private readonly InMemoryOrderStore _orderStore = new();
    private readonly ConsoleEmailSender _emailSender = new();

    public async Task<Order> CheckoutAsync(string customerEmail, decimal amount)
    {
        var authorization = await _paymentGateway.ChargeAsync(amount);
        if (!authorization.Approved)
            throw new PaymentDeclinedException(amount);

        var order = new Order(Guid.NewGuid(), customerEmail, amount, authorization.TransactionId!, DateTime.UtcNow);

        await _orderStore.SaveAsync(order);
        await _emailSender.SendAsync(customerEmail, "Order confirmed");

        return order;
    }
}
