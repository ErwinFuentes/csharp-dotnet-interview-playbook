# Design Patterns in C# / .NET 10

The 10 design patterns that come up most in .NET backend interviews. Each one is a runnable project with a "before" version showing the code smell, the pattern applied, tests, and interview questions.

All patterns use the same **e-commerce order flow** as their domain, so you learn the domain once and focus on the patterns.

### Part 1: Classic GoF patterns

| Pattern | Category | Order-flow scenario | Where .NET uses it |
|---|---|---|---|
| [Strategy](src/Strategy/README.md) | Behavioral | Choose how an order is paid | `IComparer<T>`, authentication schemes |
| [Factory](src/Factory/README.md) | Creational | Create the right customer notifier | `IHttpClientFactory`, `ILoggerFactory` |
| [Decorator](src/Decorator/README.md) | Structural | Add logging and caching to the order repository | `Stream` wrappers, `DelegatingHandler` |
| [Observer](src/Observer/README.md) | Behavioral | React when an order is placed | C# `event`, `IObservable<T>` |
| [Adapter](src/Adapter/README.md) | Structural | Wrap a third-party shipping SDK | `StreamReader`, `IChatClient` providers |

### Part 2: Patterns .NET applications are built around

| Pattern | Category | Order-flow scenario | Where .NET uses it |
|---|---|---|---|
| [Dependency Injection](src/DependencyInjection/README.md) | Architectural (IoC) | Wire up checkout; lifetimes and captive dependencies | All of ASP.NET Core |
| [Repository + Unit of Work](src/RepositoryUnitOfWork/README.md) | Data access | Save an order and reserve stock atomically in **SQL Server** | `DbContext`, `DbSet<T>` |
| [Builder](src/Builder/README.md) | Creational | Build a valid order with discounts, shipping, and gifts | `WebApplication.CreateBuilder`, `StringBuilder` |
| [Mediator (+ CQRS)](src/Mediator/README.md) | Behavioral | Commands, queries, and pipeline behaviors | MediatR-style libraries |
| [Chain of Responsibility](src/ChainOfResponsibility/README.md) | Behavioral | Validate an order: stock → fraud → credit | ASP.NET Core middleware |

## Running

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). The Repository + Unit of Work project also needs SQL Server. **LocalDB** (installed with Visual Studio) works out of the box. See [its README](src/RepositoryUnitOfWork/README.md#database-setup) to use another instance.

```bash
cd design-patterns

dotnet build                                   # build everything
dotnet test                                    # run all tests (includes SQL Server tests)
dotnet test --filter "Category!=SqlServer"     # run all tests without SQL Server
dotnet run --project src/Strategy              # run one pattern's demo
```

## Structure

```
design-patterns/
├── DesignPatterns.sln
├── src/
│   └── <Pattern>/
│       ├── README.md        # explanation + interview questions
│       ├── Before/          # the code smell the pattern fixes
│       ├── *.cs             # the pattern applied
│       └── Program.cs       # runnable demo
└── tests/
    └── DesignPatterns.Tests/  # one test class per pattern
```

Each project is independent and defines only the domain types it needs, so you can read any pattern on its own.

## What about Singleton?

Singleton is the most famous pattern, but in modern .NET you rarely implement it by hand (a private constructor plus a static `Instance`). The DI container manages it instead:

```csharp
services.AddSingleton<IExchangeRateCache, ExchangeRateCache>();
```

This gives one instance per application while keeping the class **testable** (it's injected, not reached through a static) and its lifetime **visible** in one place. A hand-written Singleton is global mutable state that hides dependencies. In an interview, mention that DI lifetimes replaced it, and that singletons must be thread-safe and must not capture scoped services (see the DI question in [senior-dotnet.md](../interview-questions/senior-dotnet.md)).
