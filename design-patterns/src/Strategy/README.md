# Strategy

> Define a family of interchangeable algorithms, put each one in its own class, and choose one at runtime.

**Scenario:** an order can be paid by card, PayPal, or bank transfer. Each method has different fees and rules.

```bash
dotnet run --project src/Strategy
```

## The problem

[`Before/PaymentServiceBefore.cs`](Before/PaymentServiceBefore.cs) puts every payment method in one `switch`. Each new method means editing and re-testing the same class, the class keeps growing, and each method's rules can't be tested in isolation. It violates the **Open/Closed Principle**.

## The solution

| Role | Class |
|---|---|
| Strategy interface | `IPaymentStrategy` |
| Concrete strategies | `CardPayment`, `PayPalPayment`, `BankTransferPayment` |
| Context | `PaymentProcessor`: picks a strategy by key and delegates to it |

```csharp
public interface IPaymentStrategy
{
    string Method { get; }
    PaymentResult Pay(Order order);
}

// The context receives ALL strategies, typically from DI
public class PaymentProcessor(IEnumerable<IPaymentStrategy> strategies) { ... }
```

Adding a payment method is now **adding a class and registering it**. `PaymentProcessor` never changes.

### With dependency injection

```csharp
services.AddSingleton<IPaymentStrategy, CardPayment>();
services.AddSingleton<IPaymentStrategy, PayPalPayment>();
services.AddSingleton<IPaymentStrategy, BankTransferPayment>();
services.AddSingleton<PaymentProcessor>(); // gets IEnumerable<IPaymentStrategy>
```

Since .NET 8 you can also use **keyed services** when the key is known at the call site:

```csharp
services.AddKeyedSingleton<IPaymentStrategy, CardPayment>("card");

public class CardCheckout([FromKeyedServices("card")] IPaymentStrategy payment) { ... }
```

## Where .NET uses it

- `IComparer<T>` passed to `List<T>.Sort()`: the sorting algorithm is fixed, the comparison strategy is pluggable.
- `JsonNamingPolicy` in `System.Text.Json`.
- ASP.NET Core **authentication schemes**: JWT, cookies, and OpenID Connect handlers are strategies selected by scheme name.

## When NOT to use it

- There are only two or three branches that rarely change. A `switch` expression is clearer.
- The "algorithms" share almost all their code. Consider a parameter instead.
- Don't create an interface for each branch "just in case". Introduce Strategy when the second or third variant actually arrives.

## Interview questions

**What's the difference between Strategy and State?**
They look the same structurally. In **Strategy** the *client* chooses the algorithm, and strategies don't know about each other. In **State** the object's *internal state* changes its behavior, and states usually trigger transitions to other states (e.g. an order moving from `Pending` to `Paid` to `Shipped`).

**How does Strategy relate to SOLID?**
It's the textbook **Open/Closed** example: open for extension (new strategy classes), closed for modification (the context). It also supports **Single Responsibility**, since each class owns one algorithm, and **Dependency Inversion**, since the context depends on `IPaymentStrategy`.

**How do you select a strategy at runtime with DI?**
Inject `IEnumerable<IPaymentStrategy>` and build a dictionary keyed by a property, as `PaymentProcessor` does. Alternatively, use keyed services (.NET 8+). Avoid injecting `IServiceProvider` and resolving by name inside business code; that's the **Service Locator** anti-pattern, which hides dependencies.

**Can a strategy be just a delegate?**
Yes. For a single method with no state, `Func<Order, PaymentResult>` is a lightweight strategy. Use a class when the strategy needs dependencies, configuration, or more than one method.
