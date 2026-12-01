# Observer

> When one object changes state, notify all interested objects automatically, without the subject knowing who they are or what they do.

**Scenario:** when an order is placed, inventory reserves stock, the customer gets an email, and analytics records revenue.

```bash
dotnet run --project src/Observer
```

## The problem

[`Before/OrderServiceBefore.cs`](Before/OrderServiceBefore.cs) calls every downstream concern directly. The order service depends on all of them, must be edited for every new reaction (loyalty points, fraud checks...), and if sending the email throws, analytics never runs and the order request fails.

## The solution

| Role | Class |
|---|---|
| Subject | `OrderService`: keeps a list of observers and notifies them |
| Observer interface | `IOrderPlacedObserver` |
| Concrete observers | `InventoryObserver`, `EmailObserver`, `AnalyticsObserver` |

```csharp
var subscription = orderService.Subscribe(new AnalyticsObserver());
// ...
subscription.Dispose(); // unsubscribe
```

Details in `OrderService` that interviewers like to hear about:
- **Failure isolation**: each observer runs in its own `try/catch`, so one failure doesn't stop the others or fail the order.
- **Snapshot before notifying**: observers can subscribe or unsubscribe during a notification without breaking the loop.
- **`IDisposable` subscriptions**: the same unsubscribe model as `IObservable<T>`.

### The built-in C# version: events

C# `event` is the Observer pattern built into the language:

```csharp
public class OrderService
{
    public event EventHandler<Order>? OrderPlaced;

    public void PlaceOrder(Order order) => OrderPlaced?.Invoke(this, order);
}

orderService.OrderPlaced += (_, order) => Console.WriteLine(order.Id);
```

Events are simpler, but an exception in one handler stops the remaining handlers, which is why this project uses explicit observers.

### In a backend app: domain events

In ASP.NET Core you'd usually register observers in DI and let the subject receive them all:

```csharp
services.AddScoped<IOrderPlacedObserver, InventoryObserver>();
services.AddScoped<IOrderPlacedObserver, EmailObserver>();

public class OrderService(IEnumerable<IOrderPlacedObserver> observers) { ... }
```

Libraries such as MediatR (`INotification` handlers) implement this as **domain events**.

## Where .NET uses it

- C# **`event`** / `EventHandler<T>`.
- **`IObservable<T>` / `IObserver<T>`**, and Reactive Extensions (Rx.NET), built on them.
- **`INotifyPropertyChanged`** in UI data binding.
- **`IOptionsMonitor<T>.OnChange`**: react to configuration reloads.
- **`DiagnosticSource`** / `DiagnosticListener`: how ASP.NET Core and `HttpClient` publish diagnostics.

## When NOT to use it

- The steps must happen in a strict order or in one transaction. Call them explicitly.
- The reaction must survive a crash or run in another service. Use a **message broker** with the **Outbox pattern**. In-process observers are lost if the process dies mid-notification.
- There's only one reaction. A direct call is easier to follow.

## Interview questions

**How can events cause memory leaks in .NET?**
The publisher holds a reference to every subscriber through the delegate. If a long-lived publisher (a singleton) has a short-lived subscriber that never unsubscribes, the subscriber can never be garbage collected. Always unsubscribe (`-=`, or `Dispose` the subscription), or use weak event patterns.

**Observer vs Publish/Subscribe?**
In **Observer**, the subject knows its observers directly and notifies them in-process, usually synchronously. In **Pub/Sub**, publishers and subscribers don't know each other; a **broker** in the middle (RabbitMQ, Azure Service Bus, Kafka) routes messages, often asynchronously and across processes. Pub/Sub is Observer scaled out to distributed systems.

**What happens if an observer is slow or throws?**
With synchronous notification, a slow observer slows the caller and an exception can break the rest of the chain. Mitigations: isolate failures (as `OrderService` does), make observers fast, or hand work to a background queue (`Channel<T>` + `BackgroundService`) or a message broker.

**Is the order in which observers run guaranteed?**
Don't rely on it. If one reaction depends on another having finished, that's a workflow, not a notification. Model it explicitly.
