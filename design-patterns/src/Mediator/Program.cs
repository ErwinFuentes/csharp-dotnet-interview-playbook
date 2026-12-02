using DesignPatterns.Mediator;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddSingleton(TimeProvider.System);
services.AddSingleton(Console.Out);
services.AddSingleton<OrderStore>();

services.AddMediator(typeof(PlaceOrderCommand).Assembly);    // finds every IRequestHandler<,>
services.AddScoped<IValidator<PlaceOrderCommand>, PlaceOrderValidator>();

// Behaviors run in registration order: logging wraps validation, which wraps the handler.
services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

await using var provider = services.BuildServiceProvider(validateScopes: true);
await using var scope = provider.CreateAsyncScope();

// An endpoint only knows the mediator. In ASP.NET Core this would be:
//   app.MapPost("/orders", (PlaceOrderCommand cmd, IMediator mediator, CancellationToken ct) => mediator.Send(cmd, ct));
var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

Console.WriteLine("Command: PlaceOrderCommand");
var orderId = await mediator.Send(new PlaceOrderCommand("ana@example.com",
[
    new OrderLineDto("BOOK-001", 2, 25.00m),
    new OrderLineDto("MUG-007", 1, 12.50m)
]));
Console.WriteLine($"  -> created order {orderId.ToString()[..8]}");

Console.WriteLine();
Console.WriteLine("Query: GetOrderSummaryQuery");
var summary = await mediator.Send(new GetOrderSummaryQuery(orderId));
Console.WriteLine($"  -> {summary!.ItemCount} items, total {summary.Total:0.00}");

Console.WriteLine();
Console.WriteLine("Invalid command (stopped by ValidationBehavior before reaching the handler):");
try
{
    await mediator.Send(new PlaceOrderCommand("not-an-email", []));
}
catch (RequestValidationException ex)
{
    foreach (var error in ex.Errors)
        Console.WriteLine($"  - {error}");
}
