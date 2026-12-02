using System.Collections.Concurrent;

namespace DesignPatterns.DependencyInjection;

public record Order(Guid Id, string CustomerEmail, decimal Amount, string TransactionId, DateTimeOffset CreatedAt);

public record PaymentAuthorization(bool Approved, string? TransactionId);

public class PaymentDeclinedException(decimal amount) : Exception($"Payment of {amount:0.00} was declined.");

// ---------------------------------------------------------------------------
// Abstractions: what CheckoutService needs, not how it's done.
// ---------------------------------------------------------------------------

public interface IPaymentGateway
{
    Task<PaymentAuthorization> ChargeAsync(decimal amount, CancellationToken ct = default);
}

public interface IOrderStore
{
    Task SaveAsync(Order order, CancellationToken ct = default);

    Task<Order?> FindAsync(Guid id, CancellationToken ct = default);
}

public interface IEmailSender
{
    Task SendAsync(string to, string subject, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------
// The service: receives everything through its constructor.
// It never calls "new" on a dependency and never reads the system clock directly.
// ---------------------------------------------------------------------------

public class CheckoutService(
    IPaymentGateway paymentGateway,
    IOrderStore orderStore,
    IEmailSender emailSender,
    TimeProvider timeProvider)
{
    public async Task<Order> CheckoutAsync(string customerEmail, decimal amount, CancellationToken ct = default)
    {
        var authorization = await paymentGateway.ChargeAsync(amount, ct);
        if (!authorization.Approved)
            throw new PaymentDeclinedException(amount);

        var order = new Order(Guid.NewGuid(), customerEmail, amount, authorization.TransactionId!, timeProvider.GetUtcNow());

        await orderStore.SaveAsync(order, ct);
        await emailSender.SendAsync(customerEmail, $"Order {order.Id.ToString()[..8]} confirmed", ct);

        return order;
    }
}

// ---------------------------------------------------------------------------
// Demo implementations. In a real app these would call Stripe, SQL Server, SMTP...
// ---------------------------------------------------------------------------

public class DemoPaymentGateway : IPaymentGateway
{
    public const decimal ApprovalLimit = 10_000m;

    public Task<PaymentAuthorization> ChargeAsync(decimal amount, CancellationToken ct = default) =>
        Task.FromResult(amount <= ApprovalLimit
            ? new PaymentAuthorization(true, $"TX-{Guid.NewGuid().ToString()[..8]}")
            : new PaymentAuthorization(false, null));
}

public class InMemoryOrderStore : IOrderStore
{
    private readonly ConcurrentDictionary<Guid, Order> _orders = new();

    public Task SaveAsync(Order order, CancellationToken ct = default)
    {
        _orders[order.Id] = order;
        return Task.CompletedTask;
    }

    public Task<Order?> FindAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_orders.GetValueOrDefault(id));
}

public class ConsoleEmailSender : IEmailSender
{
    public Task SendAsync(string to, string subject, CancellationToken ct = default)
    {
        Console.WriteLine($"  [Email] to {to}: {subject}");
        return Task.CompletedTask;
    }
}
