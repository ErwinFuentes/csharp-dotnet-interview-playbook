# Builder

> Construct a complex object step by step, then produce the final, valid object in one call.

**Scenario:** an order has a customer, lines, a shipping address, optional express shipping, an optional discount code, and an optional gift message. The shipping cost and discount depend on all of them.

```bash
dotnet run --project src/Builder
```

## The problem

[`Before/OrderBefore.cs`](Before/OrderBefore.cs) shows two common smells:

1. **Telescoping constructor**: `new OrderBefore("ana@example.com", lines, address, null, true, null, "VIP20")`. Which argument is which? Swapping two `string` parameters compiles fine and silently breaks.
2. **Public setters**: anyone can create a half-filled order (no lines, no address), and validation gets duplicated wherever orders are created.

## The solution

| Role | Type |
|---|---|
| Builder | `OrderBuilder`: fluent methods collect the parts, `Build()` validates and creates |
| Product | `Order`: immutable, with an **internal** constructor so only the builder can create it |

```csharp
var order = new OrderBuilder()
    .ForCustomer("ana@example.com")
    .AddLine("BOOK-001", 2, 25.00m)
    .AddLine("MUG-007", 1, 12.50m)
    .ShipTo(home)
    .WithDiscountCode("WELCOME10")
    .AsGift("Happy birthday!")
    .Build();
```

What `Build()` guarantees:
- **Every rule is checked**, and **all errors are reported at once**, not just the first.
- **Derived values** (discount, shipping cost) are calculated in one place.
- The resulting `Order` is **immutable and always valid**. Its lines are copied, so changing the builder afterwards doesn't affect it.

### Builders in tests

One of the most useful places for this pattern is test code. A **test data builder** starts with valid defaults, so each test only states the detail it cares about:

```csharp
private static OrderBuilder AValidOrder() => new OrderBuilder()
    .ForCustomer("ana@example.com")
    .AddLine("BOOK-001", 2, 25.00m)
    .ShipTo(Home);

[Fact]
public void Express_shipping_is_never_free() =>
    Assert.Equal(15m, AValidOrder().WithExpressShipping().Build().ShippingCost);
```

## Where .NET uses it

- **`WebApplication.CreateBuilder(args)`** → configure services → **`builder.Build()`**, the most famous builder in .NET.
- `HostApplicationBuilder`, `ConfigurationBuilder`.
- `StringBuilder`, `UriBuilder`.
- `SqlConnectionStringBuilder`, used in this repo's [Repository + Unit of Work](../RepositoryUnitOfWork/README.md) project.
- EF Core's `ModelBuilder` and `DbContextOptionsBuilder`.

## When NOT to use it

- Objects with a few required properties: a constructor, or `required` members with an object initializer, is simpler.
- Plain data (DTOs): records with `with` expressions already give you readable, non-destructive changes.
- Builders add a second class to maintain for every product. Use them when construction is genuinely complex or the rules are important.

## Interview questions

**Builder vs Factory?**
A **Factory** creates an object in one call and decides *which* type to create. A **Builder** creates *one* type of object through *several steps* that the caller controls, and is useful when there are many optional parts or validation across parts.

**Why not just use object initializers and `required` members?**
`required` guarantees a property is set, but it can't express rules across properties ("FREESHIP gives free standard shipping, but not express") or calculate derived values. Object initializers also leave the object mutable while it's being built. When construction has real rules, a builder centralizes them.

**What's the "Director" in the GoF Builder?**
An optional class that knows a sequence of builder calls for a common configuration, e.g. `OrderDirector.BuildStandardGiftOrder(builder)`. In C#, a static helper or a test data builder method (like `AValidOrder()`) usually plays this role.

**What makes a good fluent API?**
Each method returns the builder (`return this;`), method names read like a sentence, the terminal method (`Build`) is obvious, and validation happens at `Build` time, not halfway through. Copy mutable collections so the built object stays isolated from the builder.
