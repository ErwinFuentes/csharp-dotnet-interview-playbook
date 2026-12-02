using DesignPatterns.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

// ---------------------------------------------------------------------------
// 1. "Pure DI": composing the object graph by hand. No container needed.
//    The pattern is constructor injection; the container is just automation.
// ---------------------------------------------------------------------------
Console.WriteLine("1) Manual composition (pure DI):");
var manualCheckout = new CheckoutService(
    new DemoPaymentGateway(), new InMemoryOrderStore(), new ConsoleEmailSender(), TimeProvider.System);
await manualCheckout.CheckoutAsync("ana@example.com", 120m);

// ---------------------------------------------------------------------------
// 2. The same graph, built by the .NET container from registrations.
// ---------------------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("2) Container composition:");
var services = new ServiceCollection();
services.AddSingleton(TimeProvider.System);
services.AddSingleton<IPaymentGateway, DemoPaymentGateway>();
services.AddSingleton<IOrderStore, InMemoryOrderStore>(); // thread-safe, so singleton is fine
services.AddTransient<IEmailSender, ConsoleEmailSender>();
services.AddScoped<CheckoutService>();

await using (var provider = services.BuildServiceProvider(validateScopes: true))
await using (var scope = provider.CreateAsyncScope())
{
    var checkout = scope.ServiceProvider.GetRequiredService<CheckoutService>();
    await checkout.CheckoutAsync("luis@example.com", 80m);
}

// ---------------------------------------------------------------------------
// 3. Lifetimes: resolve each service twice, in two different scopes.
// ---------------------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("3) Lifetimes (two resolutions per scope):");
var lifetimeServices = new ServiceCollection()
    .AddTransient<TransientOperation>()
    .AddScoped<ScopedOperation>()
    .AddSingleton<SingletonOperation>();

await using (var provider = lifetimeServices.BuildServiceProvider(validateScopes: true))
{
    for (var request = 1; request <= 2; request++)
    {
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        Console.WriteLine(
            $"  Request {request}: " +
            $"transient {sp.GetRequiredService<TransientOperation>().Id}/{sp.GetRequiredService<TransientOperation>().Id}  " +
            $"scoped {sp.GetRequiredService<ScopedOperation>().Id}/{sp.GetRequiredService<ScopedOperation>().Id}  " +
            $"singleton {sp.GetRequiredService<SingletonOperation>().Id}/{sp.GetRequiredService<SingletonOperation>().Id}");
    }
}
Console.WriteLine("  -> transient: always new | scoped: same within a request | singleton: always the same");

// ---------------------------------------------------------------------------
// 4. Captive dependency: a singleton holding a scoped service.
// ---------------------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("4) Captive dependency:");
var captiveServices = new ServiceCollection()
    .AddScoped<ScopedOperation>()
    .AddSingleton<CaptiveSingleton>();

// Without validation (the Production default): it silently "works"...
await using (var provider = captiveServices.BuildServiceProvider())
{
    string ScopedIdSeenByRequest()
    {
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<CaptiveSingleton>().Scoped.Id;
    }

    Console.WriteLine($"  No validation: request 1 sees scoped {ScopedIdSeenByRequest()}, " +
                      $"request 2 sees scoped {ScopedIdSeenByRequest()}  <- same instance shared across requests!");
}

// ...with validation (the Development default in ASP.NET Core) it fails fast at startup.
try
{
    captiveServices.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
}
catch (AggregateException ex)
{
    Console.WriteLine($"  With validation: {ex.InnerExceptions[0].Message}");
}
