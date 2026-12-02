# Dependency Injection

> A class receives the objects it depends on from the outside, instead of creating them itself.

**Scenario:** checkout needs a payment gateway, an order store, an email sender, and the current time.

```bash
dotnet run --project src/DependencyInjection
```

The demo shows four things: composing by hand, composing with the container, the three lifetimes, and a captive dependency being caught.

## The problem

[`Before/CheckoutServiceBefore.cs`](Before/CheckoutServiceBefore.cs) creates its own dependencies with `new` and reads `DateTime.UtcNow`:

- **Tightly coupled**: switching payment providers means editing the service.
- **Untestable**: a unit test would charge the real gateway and send real emails.
- **Non-deterministic**: anything time-related can't be tested reliably.
- **Hidden dependencies**: the constructor doesn't tell you what the class needs.

## The solution

Ask for abstractions in the constructor:

```csharp
public class CheckoutService(
    IPaymentGateway paymentGateway,
    IOrderStore orderStore,
    IEmailSender emailSender,
    TimeProvider timeProvider)
```

Something else, the **composition root**, decides which implementations to use. That can be plain code ("pure DI"):

```csharp
var checkout = new CheckoutService(
    new DemoPaymentGateway(), new InMemoryOrderStore(), new ConsoleEmailSender(), TimeProvider.System);
```

Or the .NET container, which builds the graph from registrations:

```csharp
services.AddSingleton(TimeProvider.System);
services.AddSingleton<IPaymentGateway, DemoPaymentGateway>();
services.AddSingleton<IOrderStore, InMemoryOrderStore>();
services.AddTransient<IEmailSender, ConsoleEmailSender>();
services.AddScoped<CheckoutService>();
```

The **pattern** is constructor injection; the **container** is just automation for it.

In tests, every dependency is replaced by a fake, including the clock: `TimeProvider` (.NET 8+) can be faked so time-dependent logic is deterministic (see `DependencyInjectionTests`).

## Lifetimes

The demo resolves each service twice in two different scopes ("requests"):

```
Request 1: transient 62a8/95f3  scoped 6d60/6d60  singleton 4190/4190
Request 2: transient 192b/e463  scoped 1c84/1c84  singleton 4190/4190
```

| Lifetime | Instance | Typical use |
|---|---|---|
| **Transient** | New every time it's resolved | Lightweight, stateless services |
| **Scoped** | One per scope (per HTTP request in ASP.NET Core) | `DbContext`, unit of work, per-request state |
| **Singleton** | One for the whole app | Caches, configuration, thread-safe clients. **Must be thread-safe.** |

**The rule:** a service must not depend on a service with a *shorter* lifetime.

### Captive dependency

A singleton that takes a scoped service captures one instance forever. The demo shows two different requests seeing the **same** scoped instance. With a `DbContext`, that means one context shared by every user and every thread.

- With `ValidateScopes` + `ValidateOnBuild` (on by default in **Development** in ASP.NET Core), the container throws at startup:
  `Cannot consume scoped service 'ScopedOperation' from singleton 'CaptiveSingleton'.`
- In **Production** these checks are off by default, so the bug ships silently.

Singletons that need scoped services (like a `BackgroundService` needing a `DbContext`) must create a scope with `IServiceScopeFactory`. See the DI question in [senior-dotnet.md](../../../interview-questions/senior-dotnet.md).

## Where .NET uses it

Everywhere. ASP.NET Core, Worker Services, and .NET MAUI are all built on `Microsoft.Extensions.DependencyInjection`: controllers, minimal API handlers, middleware, `ILogger<T>`, `IOptions<T>`, `IHttpClientFactory`, and `DbContext` are all injected.

## When NOT to use it

- For **value objects and entities** (`Order`, `Money`): create them with `new`. DI is for services.
- Don't register everything behind an interface by reflex. An interface is worth it when there's a second implementation, a test fake, or a boundary (I/O, third party).
- Small console tools and scripts may not need a container at all. Pure DI is fine.

## Interview questions

**What's the difference between DI, IoC, and the Dependency Inversion Principle?**
- **Dependency Inversion Principle** (the D in SOLID): high-level code depends on abstractions, not on low-level details.
- **Inversion of Control**: the general idea that a framework calls your code and controls the flow, instead of your code controlling everything.
- **Dependency Injection**: a specific technique for applying both: dependencies are passed in from outside.

**Constructor, property, or method injection?**
**Constructor injection** is the default: dependencies are explicit, required, and available once the object exists. **Method injection** fits when only one operation needs the dependency (e.g. `[FromServices]` or minimal API handler parameters). **Property injection** isn't supported by the built-in container and hides optional dependencies; avoid it.

**What's the Service Locator anti-pattern?**
Injecting `IServiceProvider` and calling `GetService<T>()` inside business code. It hides real dependencies, defers failures to runtime, and makes tests harder. Acceptable in infrastructure code, such as factories, middleware, or the mediator's handler resolution.

**A constructor has 8 dependencies. What does that tell you?**
The class probably violates the Single Responsibility Principle. Split it, or group related dependencies behind a facade. DI makes the problem *visible*; it doesn't cause it.

**How do you choose between several implementations of the same interface?**
Inject `IEnumerable<T>` and choose at runtime (see the [Strategy](../Strategy/README.md) project), use **keyed services** (.NET 8+: `AddKeyedScoped` + `[FromKeyedServices("key")]`), or use a factory.
