# Repository + Unit of Work

> **Repository:** access aggregates like an in-memory collection, in domain terms, hiding how they're stored.
> **Unit of Work:** track every change made during one business transaction and commit them all at once.

**Scenario:** placing an order must reserve stock for every product **and** save the order, all or nothing, in **SQL Server** with EF Core.

```bash
dotnet run --project src/RepositoryUnitOfWork
```

## Database setup

The project uses **SQL Server LocalDB** by default, `(localdb)\MSSQLLocalDB`, which is installed with Visual Studio. No setup needed.

To use another SQL Server instance (full SQL Server, Express, Docker, Azure SQL), set an environment variable with the connection string, without a database name:

```powershell
# PowerShell, e.g. SQL Server in Docker:
#   docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=Your_strong_password1" -p 1433:1433 -d mcr.microsoft.com/mssql/server:2022-latest
$env:DESIGNPATTERNS_SQLSERVER = "Server=localhost,1433;User Id=sa;Password=Your_strong_password1;TrustServerCertificate=True"
```

- **Demo database:** the demo recreates a database called `DesignPatterns_Orders` on every run.
- **Test databases:** each test creates its own `DesignPatterns_Tests_<guid>` database and drops it afterwards.
- **Without SQL Server:** run `dotnet test --filter "Category!=SqlServer"`.
- **Schema:** the demo uses `EnsureCreated` for simplicity. Real apps should use **EF Core migrations**.

## The problem

[`Before/PlaceOrderServiceBefore.cs`](Before/PlaceOrderServiceBefore.cs) queries `DbContext` directly inside business logic and calls `SaveChanges` after each item. Every `SaveChanges` is a separate transaction. When the second item is out of stock, the first item's stock is **already committed**. The demo shows it:

```
With Unit of Work, order failed: Not enough stock for LAMP-042 ...
  After failed order (no change): BOOK-001=8, LAMP-042=1, MUG-007=4
Without Unit of Work, order failed: Not enough stock for LAMP-042 ...
  After failed 'Before' order (BOOK-001 lost 1 unit!): BOOK-001=7, ...
```

## The solution

| Role | Type |
|---|---|
| Repositories | `IProductRepository`, `IOrderRepository`: domain-focused queries, **never** call `SaveChanges` |
| Unit of Work | `IUnitOfWork`, implemented by `OrdersDbContext` |
| Application service | `PlaceOrderService`: loads, changes, and commits **once** |

```csharp
foreach (var item in items)
{
    var product = productsBySku[item.Sku];
    product.ReserveStock(item.Quantity);        // tracked, not saved
    order.Lines.Add(...);
}

orders.Add(order);                              // staged, not saved
await unitOfWork.SaveChangesAsync(ct);          // ONE transaction: stock + order + lines
```

EF Core's `DbContext` **is** a Unit of Work: it tracks changes, and `SaveChanges` writes them all in a single transaction. So `OrdersDbContext` simply implements `IUnitOfWork`. Registered as **scoped**, the repositories and the unit of work share the same `DbContext` within one request:

```csharp
services.AddDbContext<OrdersDbContext>(o => o.UseSqlServer(connectionString));
services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<OrdersDbContext>());
services.AddScoped<IProductRepository, ProductRepository>();
services.AddScoped<IOrderRepository, OrderRepository>();
```

### Optimistic concurrency

`Product.RowVersion` is a SQL Server `rowversion` column. If two requests read the last lamp and both try to buy it, the second `SaveChanges` throws `DbUpdateConcurrencyException` instead of overselling:

```
Concurrency: second buyer rejected, the last lamp was not sold twice.
```

This connects to the concurrency question in [senior-dotnet.md](../../../interview-questions/senior-dotnet.md).

## Where .NET uses it

- `DbContext` is the Unit of Work; `DbSet<T>` is a generic repository.
- NHibernate's `ISession` works the same way.

## When NOT to use it

- **Simple CRUD apps**: using `DbContext` directly in handlers is perfectly fine and is Microsoft's common recommendation. A repository that only forwards to `DbSet<T>` adds a layer without value.
- **Generic repositories** (`IRepository<T>` with `GetAll`, `Find`, `Add`, `Update`, `Delete` for every entity): widely considered an anti-pattern on top of EF Core. They hide EF's power (projections, `Include`, `AsNoTracking`) and leak through `IQueryable` anyway.

## Interview questions

**Do you need a repository on top of EF Core?**
It depends, and a senior answer shows both sides.
- **For:** domain-focused API (`GetBySkusAsync`, not arbitrary queries), the aggregate is always loaded completely (`Include(o => o.Lines)` lives in one place), EF stays out of the domain and application layers, and it's common in DDD.
- **Against:** `DbContext` already is a Repository + Unit of Work, extra abstraction costs time, and the testability argument is weaker today because you can test against a real database (LocalDB, Testcontainers) as this project does.

**Why shouldn't repositories call `SaveChanges`?**
Because then each repository commits independently, and a business operation spanning several repositories can no longer be atomic. Committing is the Unit of Work's responsibility, decided by the application service.

**What if you need several `SaveChanges` calls in one transaction?**
Use an explicit transaction: `await using var tx = await db.Database.BeginTransactionAsync();` and `await tx.CommitAsync();`. If retry-on-failure is enabled (`EnableRetryOnFailure`), wrap the whole block in `db.Database.CreateExecutionStrategy().ExecuteAsync(...)` so the full transaction is retried as a unit.

**Why is `DbContext` registered as scoped?**
It's not thread-safe and its change tracker grows with every entity loaded. One per request isolates users from each other and keeps memory bounded. A singleton `DbContext` is a classic production bug.

**Optimistic vs pessimistic concurrency?**
Optimistic: no locks; detect conflicts at save time with a version column (`rowversion`) and retry or report. Best when conflicts are rare. Pessimistic: lock rows when reading (`UPDLOCK`, `SELECT ... FOR UPDATE`) so others wait. Use it when conflicts are frequent and retries are expensive.
