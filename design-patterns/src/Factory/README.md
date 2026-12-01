# Factory

> Move object creation into one place, so callers ask for *what* they need without knowing *which concrete class* provides it.

**Scenario:** when an order ships, the customer is notified by email, SMS, or push notification, depending on their preference.

```bash
dotnet run --project src/Factory
```

## The problem

[`Before/OrderNotificationServiceBefore.cs`](Before/OrderNotificationServiceBefore.cs) creates notifiers with `new` inside business logic. Every class that sends notifications repeats the same `if`/`switch`, depends on every concrete notifier, and can't be unit tested with a fake.

## The solution

This project shows the two forms you'll be asked about:

### 1. A factory behind an interface (the common .NET form)

| Role | Class |
|---|---|
| Product | `INotifier` |
| Concrete products | `EmailNotifier`, `SmsNotifier`, `PushNotifier` |
| Factory | `INotifierFactory` / `NotifierFactory` |
| Client | `OrderNotificationService`: depends only on `INotifierFactory` |

```csharp
public INotifier Create(NotificationChannel channel) => channel switch
{
    NotificationChannel.Email => new EmailNotifier(),
    NotificationChannel.Sms   => new SmsNotifier(),
    NotificationChannel.Push  => new PushNotifier(),
    _ => throw new ArgumentOutOfRangeException(nameof(channel))
};
```

The `switch` still exists, but in **one** place, and clients can be tested with a fake factory (see `FactoryTests`).

### 2. The classic GoF Factory Method

[`FactoryMethod.cs`](FactoryMethod.cs): a base class defines the workflow and **subclasses override a creation method**.

```csharp
public abstract class OrderConfirmationSender
{
    protected abstract INotifier CreateNotifier(); // the factory method

    public string SendConfirmation(Guid orderId, string recipient) =>
        CreateNotifier().Send(recipient, $"Order {orderId} is confirmed.");
}

public class EmailConfirmationSender : OrderConfirmationSender
{
    protected override INotifier CreateNotifier() => new EmailNotifier();
}
```

### In a real app

If the notifiers have dependencies (an SMTP client, an API key), the factory shouldn't `new` them. Register them in DI and let the factory resolve them, or register a factory delegate:

```csharp
services.AddTransient<EmailNotifier>();
services.AddTransient<SmsNotifier>();
services.AddSingleton<INotifierFactory, DiNotifierFactory>();

public class DiNotifierFactory(IServiceProvider provider) : INotifierFactory
{
    public INotifier Create(NotificationChannel channel) => channel switch
    {
        NotificationChannel.Email => provider.GetRequiredService<EmailNotifier>(),
        NotificationChannel.Sms   => provider.GetRequiredService<SmsNotifier>(),
        _ => throw new ArgumentOutOfRangeException(nameof(channel))
    };
}
```

Careful: a singleton factory resolves from the **root** provider. If the notifiers are scoped, inject `IServiceScopeFactory` or make the factory scoped as well, to avoid a captive dependency.

A factory is one of the few places where using `IServiceProvider` directly is acceptable, because creation is its whole job.

## Where .NET uses it

- **`IHttpClientFactory`**: creates `HttpClient`s that share pooled, rotated handlers.
- **`ILoggerFactory`**: creates `ILogger` instances per category.
- **`DbProviderFactory`** (ADO.NET): an *Abstract Factory* that creates matching connections, commands, and parameters for one database provider.
- DI factory registrations: `services.AddSingleton<IFoo>(sp => new Foo(...))`.

## When NOT to use it

- DI can already create the object. Inject it directly instead of injecting a factory for it.
- There's only one implementation and no creation logic. `new` is fine.

## Interview questions

**What's the difference between Simple Factory, Factory Method, and Abstract Factory?**
- **Simple Factory**: one class/method that creates objects based on a parameter (`NotifierFactory.Create(channel)`). Not a formal GoF pattern, but the most common in practice.
- **Factory Method**: a base class declares a creation method and **subclasses** decide the concrete type (`OrderConfirmationSender`). Uses inheritance.
- **Abstract Factory**: an interface that creates **families of related objects** that must be used together, e.g. `DbProviderFactory` creating a matching `SqlConnection` + `SqlCommand`. Uses composition.

**Why does `IHttpClientFactory` exist?**
Creating and disposing `HttpClient` per request can exhaust sockets (connections linger in `TIME_WAIT`). A single static `HttpClient` fixes that but doesn't respect DNS changes. `IHttpClientFactory` pools and periodically rotates the underlying `HttpMessageHandler`s, solving both, and adds named/typed clients and resilience configuration.

**Isn't injecting a factory just a Service Locator?**
No, as long as the factory has a narrow, typed purpose (`INotifierFactory.Create(channel)`). Service Locator is when business code asks a general container for *any* type, hiding its real dependencies.

**When would you inject `Func<T>` instead of a factory interface?**
When you just need "a new instance later" with no selection logic. An interface is clearer when there's a parameter (like the channel) or when you want a named, mockable abstraction.
