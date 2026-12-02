# Chain of Responsibility

> Pass a request along a chain of handlers. Each handler either handles it (and can stop the chain) or passes it to the next one.

**Scenario:** before an order is accepted, it goes through a chain of checks: not empty → in stock → fraud → credit limit.

```bash
dotnet run --project src/ChainOfResponsibility
```

```
Valid order        APPROVED
                   checks run: NotEmptyCheck -> StockCheck -> FraudCheck -> CreditLimitCheck
Out of stock       REJECTED by StockCheck: Only 1 of LAMP-042 in stock.
                   checks run: NotEmptyCheck -> StockCheck
```

When stock fails, the slow fraud check **never runs**: the chain short-circuits.

## The problem

[`Before/OrderValidatorBefore.cs`](Before/OrderValidatorBefore.cs) puts every rule in one growing method. Rules can't be reordered, reused, turned on per country or tenant, or tested in isolation, and every new rule means editing the whole thing.

## The solution

This project uses the **middleware style**, the form .NET developers see every day:

| Role | Type |
|---|---|
| Handler | `IOrderCheck`: `CheckAsync(context, next)` |
| Concrete handlers | `NotEmptyCheck`, `StockCheck`, `FraudCheck`, `CreditLimitCheck` |
| Chain builder | `OrderValidationPipeline`: links the checks in the given order |

Each check decides whether to stop or continue:

```csharp
public Task<CheckResult> CheckAsync(OrderCheckContext context, OrderCheckDelegate next)
{
    if (/* rule fails */)
        return Task.FromResult(CheckResult.Rejected(nameof(StockCheck), "..."));  // stop here

    return next(context);                                                          // pass it on
}
```

The pipeline is built once, from the last check to the first, exactly like ASP.NET Core composes `app.Use(...)` middleware:

```csharp
OrderCheckDelegate pipeline = _ => Task.FromResult(CheckResult.Approved);   // end of the chain
foreach (var check in checks.Reverse())
{
    var next = pipeline;
    pipeline = context => check.CheckAsync(context, next);
}
```

**Order matters:** put cheap, local checks first and slow or expensive ones (an external fraud API) last, so most rejections never pay for them.

### The classic GoF form

The original pattern links handler objects directly:

```csharp
public abstract class Handler
{
    private Handler? _next;
    public Handler SetNext(Handler next) { _next = next; return next; }
    public virtual CheckResult Handle(Order order) => _next?.Handle(order) ?? CheckResult.Approved;
}
```

It works, but the middleware form is easier to compose from DI (`IEnumerable<IOrderCheck>`), and it's the shape interviewers expect you to connect to ASP.NET Core.

## Where .NET uses it

- **ASP.NET Core middleware**: each component can handle the request, short-circuit (e.g. static files, auth failures), or call `next`.
- **`DelegatingHandler`**: the `HttpClient` handler pipeline.
- **Mediator pipeline behaviors**: see the [Mediator](../Mediator/README.md) project.
- **Exception handling**: `catch` blocks and exception filters are tried in order until one handles the exception.

## When NOT to use it

- A fixed sequence of two or three steps that will never change: a plain method is clearer.
- Every handler must always run, and none can stop the chain: that's a simple loop over a list (or a Decorator stack), not really a chain.
- Very long chains are hard to debug. Log which handler stopped the request, as `CheckResult.FailedCheck` does here.

## Interview questions

**How does ASP.NET Core middleware relate to Chain of Responsibility?**
Middleware *is* a Chain of Responsibility. Each component receives `HttpContext` and a `RequestDelegate next`. It can do work before and after `next`, or short-circuit by not calling it. That's why the order of `app.Use...` calls matters (see the middleware question in [senior-dotnet.md](../../../interview-questions/senior-dotnet.md)).

**Chain of Responsibility vs Decorator?**
Same structure (each element wraps the next), different intent. A **decorator** always forwards the call and *adds* behavior. A **chain handler** may *stop* the request, and usually only one handler is expected to handle it. Middleware mixes both: logging middleware decorates, auth middleware short-circuits.

**What happens if no handler handles the request?**
You need a defined end of the chain. Here it's "approved". In ASP.NET Core, a request that reaches the end of the pipeline returns 404. Always decide what the terminal behavior is.

**How would you make the chain configurable per tenant or country?**
Register checks in DI, possibly keyed or filtered by configuration, and build the pipeline from the selected list. New rules are new classes, and enabling them is configuration, not code changes to existing checks.
