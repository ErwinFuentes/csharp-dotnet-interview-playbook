# Mediator (+ CQRS)

> Objects don't call each other directly. They send requests through a mediator, which routes each one to its handler.

**Scenario:** an "orders API" with a command (place an order) and a query (get an order summary), plus logging and validation applied to every request.

```bash
dotnet run --project src/Mediator
```

## The problem

[`Before/OrdersControllerBefore.cs`](Before/OrdersControllerBefore.cs) is a **fat controller**:
- Each action mixes validation, logging, and business logic.
- The controller depends on everything that any of its actions needs.
- Logging and validation are copy-pasted into every new action.
- The business logic can't be reused from a background job or a message consumer.

## The solution

A small mediator in [`Mediator.cs`](Mediator.cs), about 60 lines and built in the style of MediatR:

| Role | Type |
|---|---|
| Request | `IRequest<TResponse>`: a command or query as a plain record |
| Handler | `IRequestHandler<TRequest, TResponse>`: exactly **one** per request |
| Mediator | `IMediator.Send(request)`: finds the handler and runs it |
| Pipeline behaviors | `IPipelineBehavior<TRequest, TResponse>`: cross-cutting steps around every handler |

The endpoint only knows the mediator:

```csharp
app.MapPost("/orders", (PlaceOrderCommand cmd, IMediator mediator, CancellationToken ct) =>
    mediator.Send(cmd, ct));
```

Each feature is a **vertical slice**: request + handler + validator in one place ([`Orders.cs`](Orders.cs)):

```csharp
public record PlaceOrderCommand(string CustomerEmail, IReadOnlyList<OrderLineDto> Lines) : IRequest<Guid>;

public class PlaceOrderHandler(OrderStore store, TimeProvider time) : IRequestHandler<PlaceOrderCommand, Guid>
{
    public Task<Guid> Handle(PlaceOrderCommand command, CancellationToken ct) { ... }
}
```

Logging and validation are written **once**, as behaviors, and apply to every request:

```csharp
services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));    // outermost
services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
```

The behaviors form a [Chain of Responsibility](../ChainOfResponsibility/README.md) around the handler. That's why an invalid command never reaches the handler.

### How the mediator finds the handler

`Send<TResponse>(IRequest<TResponse> request)` only knows the response type at compile time. The mediator builds a small generic wrapper for the request's runtime type, using reflection once per request type and then caching it, so it can resolve `IRequestHandler<PlaceOrderCommand, Guid>` from DI. This is essentially what MediatR does internally.

## CQRS in one paragraph

**Command Query Responsibility Segregation** separates operations that **change** state (commands: `PlaceOrderCommand`) from operations that **read** it (queries: `GetOrderSummaryQuery`). Each can then be optimized independently. For example, queries can skip change tracking, use projections or raw SQL, or read from a cache or read replica. CQRS does **not** require separate databases, event sourcing, or a mediator; those are optional extras.

## Where .NET uses it

- **MediatR** popularized this in .NET. In 2025 it moved to a commercial license, which is one reason teams now write a small mediator themselves (like this one) or use alternatives such as source-generated mediators or Wolverine.
- The **classic GoF Mediator** is different and shows up in UI code: a dialog coordinating its controls, or a chat room relaying messages between users, so components don't reference each other.

## When NOT to use it

- **Small apps or simple CRUD**: injecting a service into the endpoint is simpler and easier to navigate.
- **Indirection cost**: "Go to definition" on `mediator.Send(...)` doesn't take you to the handler, which makes code harder to follow for newcomers.
- **Handlers calling other handlers through the mediator** quickly becomes a hidden call graph. Share logic through normal services instead.

## Interview questions

**Mediator vs Observer?**
A mediator `Send` goes to **exactly one** handler and returns a response (request/response). An observer/notification goes to **zero or more** subscribers and returns nothing. MediatR has both: `Send` (Mediator) and `Publish` (Observer).

**What are pipeline behaviors good for?**
Cross-cutting concerns applied uniformly: logging, validation, authorization, caching for queries, transactions for commands, performance metrics. They're the mediator equivalent of ASP.NET Core middleware.

**Does CQRS mean two databases?**
No. The minimum is separating command and query *models and handlers* in code, all against the same database. Separate read stores, eventual consistency, and event sourcing are optional steps you add only when scale or complexity requires them.

**Isn't the mediator just a service locator?**
The *mediator itself* uses the container to find handlers, which is acceptable infrastructure code. Business code still receives its dependencies through constructors. The real risk is architectural: when everything goes through `Send`, dependencies between features become invisible, so keep handlers independent.
