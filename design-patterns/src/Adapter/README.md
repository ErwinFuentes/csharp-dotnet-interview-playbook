# Adapter

> Convert the interface of an existing class into the interface your code expects, so incompatible pieces can work together.

**Scenario:** we ship orders through a third-party shipping SDK that we can't change. Its API doesn't match our conventions.

```bash
dotnet run --project src/Adapter
```

## The problem

The vendor SDK ([`LegacyShippingApi.cs`](LegacyShippingApi.cs)) clashes with our code:

| Our conventions | Vendor SDK |
|---|---|
| Kilograms | Pounds |
| `decimal` money | Integer cents |
| `DateOnly` | `"yyyyMMdd"` strings |
| Exceptions for failures | Status codes + error strings |
| `async` methods | Synchronous methods |

[`Before/CheckoutServiceBefore.cs`](Before/CheckoutServiceBefore.cs) calls the SDK directly. The translation leaks into business code, gets copied wherever shipping is needed, and switching vendors means touching all of it.

## The solution

| Role | Class |
|---|---|
| Target (our interface) | `IShippingService` |
| Adaptee (their API) | `LegacyShippingApi` |
| Adapter | `LegacyShippingAdapter`: implements `IShippingService` using `LegacyShippingApi` |

```csharp
public class LegacyShippingAdapter(LegacyShippingApi legacyApi) : IShippingService
{
    public Task<Shipment> ShipAsync(Order order, Address destination, CancellationToken ct = default)
    {
        var response = legacyApi.CreateConsignment(new LegacyShipmentRequest
        {
            CountryIso = destination.CountryCode.ToUpperInvariant(),
            WeightLbs = (double)order.WeightKg * PoundsPerKilogram,
            // ...
        });

        if (response.StatusCode != 200)
            throw new ShippingException(TranslateError(response));

        return Task.FromResult(new Shipment(
            response.TrackingCode!,
            DateOnly.ParseExact(response.EtaYyyyMmDd!, "yyyyMMdd", CultureInfo.InvariantCulture),
            response.CostInCents / 100m));
    }
}
```

All the vendor's quirks live in **one class**. Replacing the vendor means writing one new adapter; the rest of the app is untouched. Business code can also be tested with a fake `IShippingService` instead of mocking the vendor SDK.

### A note on sync APIs and `async`

The vendor API is synchronous. The adapter returns `Task.FromResult(...)` rather than wrapping the call in `Task.Run`. In a web app, `Task.Run` just moves the same blocking work to another thread pool thread, which adds overhead without freeing anything. If the real SDK makes network calls, prefer its async methods, or an SDK that has them.

## Where .NET uses it

- **`StreamReader`** adapts a byte-oriented `Stream` to the text-oriented `TextReader` interface.
- **`Microsoft.Extensions.AI`** providers adapt vendor SDKs (OpenAI, Azure OpenAI, Ollama) to the common `IChatClient` interface (see [ai-for-dotnet.md](../../../interview-questions/ai-for-dotnet.md)).
- **Logging providers** adapt Serilog, NLog, and others to `ILogger`.

## When NOT to use it

- You own both sides. Change the interface instead of adapting it.
- The third-party API is already clean and matches your model. A thin adapter adds a layer with no value. (Many teams still wrap external SDKs anyway for testability and to keep vendor types out of the domain.)

## Interview questions

**Adapter vs Facade?**
An **Adapter** makes an existing interface fit a *specific interface the client expects*, usually one-to-one. A **Facade** provides a *new, simpler interface* over a complex subsystem of many classes (e.g. one `CheckoutFacade` over payment, inventory, and shipping). Adapter is about compatibility; Facade is about simplicity.

**Adapter vs Decorator?**
A decorator keeps the **same** interface and adds behavior. An adapter **changes** the interface and adds no new behavior beyond translation.

**What's an Anti-Corruption Layer?**
A DDD term for the same idea at the architectural level: a boundary of adapters and translators that keeps an external or legacy system's model from leaking into your domain model. `LegacyShippingAdapter` is a tiny anti-corruption layer.

**Object adapter vs class adapter?**
An **object adapter** wraps the adaptee (composition), which is what this project does. A **class adapter** inherits from the adaptee and implements the target interface. C# has single inheritance and many SDK classes are sealed, so object adapters are the norm in .NET.
