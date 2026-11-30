# Senior Backend C# / .NET Interview Questions

> Answers target modern .NET (8+) and ASP.NET Core unless stated otherwise.

---

## 1) What are the key differences between IEnumerable, IQueryable, and IAsyncEnumerable?

### What interviewers are looking for
- Understanding of execution model
- Expression trees knowledge
- EF Core translation behavior
- Performance awareness

### What a senior developer would answer

The key difference is **where and how the query executes**.

- `IEnumerable<T>` executes LINQ operators **in memory** using delegates (`Func<T, bool>`). If you call `.ToList()` before filtering, you pull all data into memory and then filter — dangerous with large datasets.
- `IQueryable<T>` builds an **expression tree** (`Expression<Func<T, bool>>`), not delegates. A provider such as EF Core translates that tree into SQL, so filtering, joins, and projections happen in the database.
- `IAsyncEnumerable<T>` streams results asynchronously, item by item. With EF Core (`AsAsyncEnumerable()`) or ASP.NET Core endpoints, it lets you process or return large result sets without buffering everything in memory.

A subtle trap: `IQueryable<T>` **inherits from** `IEnumerable<T>`. Passing a query to a method that accepts `IEnumerable<T>` silently switches every subsequent operator to in-memory LINQ:

```csharp
// Looks harmless, but the Where runs in memory after loading the whole table
IEnumerable<Order> FilterPaid(IEnumerable<Order> orders) => orders.Where(o => o.IsPaid);

var paid = FilterPaid(db.Orders).ToList(); // SELECT * FROM Orders
```

In production, accidental materialization is a common performance issue. A senior developer is deliberate about **where materialization happens**.

---

## 2) Explain dependency injection in .NET and service lifetimes.

### What interviewers are looking for
- Deep lifecycle understanding
- Thread-safety awareness
- Architectural reasoning

### What a senior developer would answer

DI is not just about injecting services — it's about **controlling object lifetime and coupling**.

- **Transient**: new instance every time it's resolved.
- **Scoped**: one instance per *scope*. In ASP.NET Core a scope is created per HTTP request, which is why `DbContext` is scoped.
- **Singleton**: one instance for the app's lifetime — must be thread-safe.

The classic bug is a **captive dependency**: a Singleton that takes a Scoped service (e.g. `DbContext`) in its constructor. The scoped instance is captured forever and shared across requests and threads.

- In the **Development** environment, scope validation (`ValidateScopes`) throws at startup, so you notice.
- In **Production**, validation is off by default — it fails **silently**, producing stale data and concurrency bugs.

Background services (`BackgroundService` / `IHostedService`) are singletons, so they must create their own scope:

```csharp
public class CleanupWorker(IServiceScopeFactory scopeFactory) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            // ... work with db ...
            await Task.Delay(TimeSpan.FromMinutes(5), ct);
        }
    }
}
```

Another subtle leak: disposable Transient services resolved from the **root** provider are tracked and only disposed when the app shuts down.

A senior developer designs services with lifetime in mind and avoids shared mutable state in singletons unless it's properly synchronized.

---

## 3) What are async/await pitfalls in C#?

### What interviewers are looking for
- Thread pool understanding
- Deadlock awareness
- Real-world async mistakes

### What a senior developer would answer

The biggest mistake is **sync-over-async**: blocking with `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()`.

- In UI apps or legacy ASP.NET (with a `SynchronizationContext`) this causes **deadlocks**.
- ASP.NET Core has no `SynchronizationContext`, so deadlocks are rare — but blocking still causes **thread pool starvation** under load.

Other pitfalls:
- **`async void`**: exceptions can't be awaited or caught by the caller and crash the process. Only use it for event handlers.
- **Fire-and-forget** (`_ = DoWorkAsync();`): exceptions are lost and work dies on shutdown. Use a queue + `BackgroundService` instead.
- **Overusing `Task.Run`** in web apps: it just moves work to another thread pool thread and adds overhead.
- **Not flowing `CancellationToken`**: requests that the client abandoned keep consuming resources.
- **Missing `ConfigureAwait(false)` in library code**: libraries may run under a `SynchronizationContext` they don't control. (In ASP.NET Core application code it's unnecessary.)
- Not distinguishing **CPU-bound** (needs a thread) from **I/O-bound** (needs no thread while waiting) work.

A senior developer thinks in terms of scalability: async improves **throughput**, not the speed of a single request.

---

## 4) Explain SOLID principles with backend examples.

### What interviewers are looking for
- Practical understanding
- Trade-off awareness
- Maintainability mindset

### What a senior developer would answer

SOLID is about maintainability at scale.

- **S — Single Responsibility**: a service that validates, persists, and sends emails has three reasons to change. Split it into a validator, a repository/handler, and a notifier.
- **O — Open/Closed**: instead of adding another `if` to payment logic for every new provider, introduce an `IPaymentProvider` strategy and register new implementations.
- **L — Liskov Substitution**: subtypes must honor the base contract. A `ReadOnlyRepository` that implements `IRepository` but throws `NotSupportedException` on `Save` breaks callers — that's a sign the abstraction is wrong.
- **I — Interface Segregation**: prefer small, focused interfaces (`IOrderReader`, `IOrderWriter`) over one fat `IOrderService` that forces consumers to depend on methods they don't use.
- **D — Dependency Inversion**: high-level policy (application services) depends on abstractions; infrastructure (EF Core, HTTP clients) implements them.

But overengineering is also bad. An interface with one implementation and no test seam is just noise. A senior knows when **not** to add abstractions yet.

---

## 5) How does middleware work in ASP.NET Core?

### What interviewers are looking for
- Pipeline understanding
- Ordering importance
- Performance impact

### What a senior developer would answer

Middleware is a chain of delegates forming a request pipeline. Each component can do work before and after calling `next()`, or **short-circuit** the pipeline by not calling it.

Order matters. A typical order is:

```csharp
app.UseExceptionHandler("/error"); // first, so it catches everything below
app.UseHsts();
app.UseHttpsRedirection();
app.UseStaticFiles();              // short-circuits for static files
app.UseRouting();
app.UseCors();
app.UseAuthentication();           // who are you?
app.UseAuthorization();            // are you allowed?
app.MapControllers();              // endpoints last
```

Since .NET 6, `WebApplication` adds routing automatically, so an explicit `UseRouting()` is only needed when you want to control where routing happens, as above.

Getting it wrong has real consequences: authorization before authentication rejects valid users, and CORS after auth breaks preflight requests.

In high-performance systems, every middleware adds latency to every request, so keep the pipeline minimal.

---

## 6) How do you handle concurrency in backend systems?

### What interviewers are looking for
- Real distributed system knowledge
- Race condition mitigation
- Scalability awareness

### What a senior developer would answer

Concurrency isn't just about threads — in a multi-instance deployment it's a distributed systems problem.

Techniques:
- **Optimistic concurrency** (EF Core `RowVersion` / concurrency tokens) for most cases — detect conflicts and retry or report.
- **Pessimistic locking** only when contention is high and conflicts are expensive.
- **Idempotency keys** for APIs so retries don't create duplicates.
- **Distributed locks** (e.g. Redis) for multi-instance coordination — with expirations, and with the awareness that they're not perfectly safe.
- Avoid shared mutable state; in-process, prefer `Channel<T>`, `ConcurrentDictionary`, or immutable data over manual `lock`.

In microservices, eventual consistency is often preferable to distributed transactions.

A senior designs for horizontal scaling from day one.

---

## 7) Task vs ValueTask vs Thread?

### What interviewers are looking for
- Runtime knowledge
- Allocation awareness
- Performance reasoning

### What a senior developer would answer

- **Thread**: an OS resource with its own stack (typically 1–1.5 MB reserved, depending on the OS). Expensive to create; rarely created manually.
- **Task**: a promise representing an operation that completes in the future. It does **not** imply a thread. An I/O-bound task (HTTP call, DB query) holds **no thread** while waiting — the OS notifies on completion. Only CPU-bound work started with `Task.Run` occupies a thread pool thread.
- **ValueTask**: a struct that avoids allocating a `Task` when the result is often available synchronously (e.g. a cache hit).

`ValueTask` comes with strict rules:
- Await it **only once**.
- Don't await it concurrently.
- Don't call `.Result` unless it has already completed.
- If you need any of those, call `.AsTask()`.

Use `ValueTask` only in hot paths proven by profiling. Premature optimization is worse than a small allocation.

---

## 8) How would you improve performance in a high-traffic API?

### What interviewers are looking for
- Systematic thinking
- Measurement-first mindset
- Multi-layer optimization

### What a senior developer would answer

First: **measure**. Use APM (Application Insights, OpenTelemetry), `dotnet-counters`, `dotnet-trace`, and load tests to find the real bottleneck.

Then optimize:

- **Database**: indexing, query plans, avoid N+1 queries, project only needed columns, `AsNoTracking()` for reads.
- **Caching**: in-memory, distributed (Redis), or output caching for whole responses.
- **HTTP clients**: use `IHttpClientFactory` to avoid socket exhaustion and add resilience (timeouts, retries).
- **Payloads**: reduce size, paginate, enable response compression.
- **Async I/O** end to end — no sync-over-async.
- **Rate limiting** to protect the system from spikes.
- **Scale horizontally** once the code is efficient.

Performance tuning without metrics is guessing.

---

## 9) record vs class?

### What interviewers are looking for
- Equality semantics
- Immutability benefits
- DDD awareness

### What a senior developer would answer

`record` gives **value-based equality**, a readable `ToString()`, and non-destructive mutation with `with` expressions. It's ideal for DTOs, messages, and domain value objects.

Caveats a senior should mention:
- Records are **immutable only when you write them that way**. Positional records (`record Money(decimal Amount, string Currency)`) generate `init`-only properties, but a record with `{ get; set; }` properties is mutable.
- Equality is **shallow**. A `List<T>` property is compared by reference, so two records with equal lists are not equal.
- `record struct` exists for small value types without heap allocation.
- Records are a poor fit for **EF Core entities**, whose identity is their key, not their values, and which change-tracking mutates.

`class` is better when identity and lifecycle matter (entities, services).

Immutability reduces bugs, especially in concurrent code.

---

## 10) How would you design a scalable microservices backend?

### What interviewers are looking for
- System design depth
- Trade-off awareness
- Operational maturity

### What a senior developer would answer

First question: **do we really need microservices?** A well-structured modular monolith is often the right start.

If yes:

- Define **bounded contexts** around business capabilities.
- **Database per service** — no shared tables.
- Prefer **asynchronous, event-driven** communication through a message broker.
- Use the **Outbox pattern** so a DB change and its event are published reliably together.
- Use **Sagas** (orchestration or choreography) instead of distributed transactions.
- An **API Gateway** for routing, auth, and rate limiting.
- **Observability**: structured logs, metrics, and distributed tracing (OpenTelemetry).
- **Resilience**: timeouts, retries with backoff, circuit breakers, and idempotent consumers.

Microservices increase operational complexity, so invest heavily in monitoring and CI/CD automation.

A senior developer understands that architecture is about trade-offs, not trends.
