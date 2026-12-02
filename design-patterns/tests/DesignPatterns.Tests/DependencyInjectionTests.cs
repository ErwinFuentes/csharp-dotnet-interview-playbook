using DesignPatterns.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace DesignPatterns.Tests;

public class DependencyInjectionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly FakePaymentGateway _gateway = new();
    private readonly InMemoryOrderStore _store = new();
    private readonly RecordingEmailSender _email = new();
    private readonly CheckoutService _checkout;

    public DependencyInjectionTests()
    {
        // Constructor injection is what makes this test possible: every dependency is a fake.
        _checkout = new CheckoutService(_gateway, _store, _email, new FixedTimeProvider(Now));
    }

    [Fact]
    public async Task Checkout_charges_saves_and_emails_using_injected_dependencies()
    {
        var order = await _checkout.CheckoutAsync("ana@example.com", 120m);

        Assert.Equal(Now, order.CreatedAt); // deterministic, thanks to the injected TimeProvider
        Assert.Equal("TX-TEST", order.TransactionId);
        Assert.NotNull(await _store.FindAsync(order.Id));
        Assert.Equal("ana@example.com", Assert.Single(_email.Recipients));
    }

    [Fact]
    public async Task Declined_payment_saves_nothing_and_sends_no_email()
    {
        _gateway.Approve = false;

        await Assert.ThrowsAsync<PaymentDeclinedException>(() => _checkout.CheckoutAsync("ana@example.com", 120m));

        Assert.Empty(_email.Recipients);
    }

    [Fact]
    public async Task Lifetimes_behave_as_documented()
    {
        var services = new ServiceCollection()
            .AddTransient<TransientOperation>()
            .AddScoped<ScopedOperation>()
            .AddSingleton<SingletonOperation>();
        await using var provider = services.BuildServiceProvider(validateScopes: true);

        await using var scope1 = provider.CreateAsyncScope();
        await using var scope2 = provider.CreateAsyncScope();
        var sp1 = scope1.ServiceProvider;
        var sp2 = scope2.ServiceProvider;

        Assert.NotSame(sp1.GetRequiredService<TransientOperation>(), sp1.GetRequiredService<TransientOperation>());
        Assert.Same(sp1.GetRequiredService<ScopedOperation>(), sp1.GetRequiredService<ScopedOperation>());
        Assert.NotSame(sp1.GetRequiredService<ScopedOperation>(), sp2.GetRequiredService<ScopedOperation>());
        Assert.Same(sp1.GetRequiredService<SingletonOperation>(), sp2.GetRequiredService<SingletonOperation>());
    }

    [Fact]
    public void Scope_validation_detects_a_captive_dependency_at_startup()
    {
        var services = new ServiceCollection()
            .AddScoped<ScopedOperation>()
            .AddSingleton<CaptiveSingleton>();

        var ex = Assert.Throws<AggregateException>(() => services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }));

        Assert.Contains("Cannot consume scoped service", ex.InnerExceptions[0].Message);
    }

    private class FakePaymentGateway : IPaymentGateway
    {
        public bool Approve { get; set; } = true;

        public Task<PaymentAuthorization> ChargeAsync(decimal amount, CancellationToken ct = default) =>
            Task.FromResult(new PaymentAuthorization(Approve, Approve ? "TX-TEST" : null));
    }

    private class RecordingEmailSender : IEmailSender
    {
        public List<string> Recipients { get; } = [];

        public Task SendAsync(string to, string subject, CancellationToken ct = default)
        {
            Recipients.Add(to);
            return Task.CompletedTask;
        }
    }

    private class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
