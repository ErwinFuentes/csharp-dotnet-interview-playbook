using DesignPatterns.Mediator;
using Microsoft.Extensions.DependencyInjection;

namespace DesignPatterns.Tests;

public class MediatorTests
{
    private static readonly OrderLineDto[] Lines = [new("BOOK-001", 2, 25m), new("MUG-007", 1, 12.50m)];

    [Fact]
    public async Task Command_and_query_are_dispatched_to_their_handlers()
    {
        await using var provider = BuildProvider();
        var mediator = provider.GetRequiredService<IMediator>();

        var id = await mediator.Send(new PlaceOrderCommand("ana@example.com", Lines));
        var summary = await mediator.Send(new GetOrderSummaryQuery(id));

        Assert.NotNull(summary);
        Assert.Equal(3, summary.ItemCount);
        Assert.Equal(62.50m, summary.Total);
    }

    [Fact]
    public async Task Query_for_unknown_order_returns_null()
    {
        await using var provider = BuildProvider();

        Assert.Null(await provider.GetRequiredService<IMediator>().Send(new GetOrderSummaryQuery(Guid.NewGuid())));
    }

    [Fact]
    public async Task Validation_behavior_stops_invalid_commands_before_the_handler()
    {
        await using var provider = BuildProvider();
        var mediator = provider.GetRequiredService<IMediator>();

        var ex = await Assert.ThrowsAsync<RequestValidationException>(
            () => mediator.Send(new PlaceOrderCommand("not-an-email", [])));

        Assert.Equal(2, ex.Errors.Count);
    }

    [Fact]
    public async Task Behaviors_run_in_registration_order_around_the_handler()
    {
        var calls = new List<string>();
        await using var provider = BuildProvider(services =>
        {
            services.AddSingleton(calls);
            services.AddScoped(typeof(IPipelineBehavior<,>), typeof(FirstBehavior<,>));
            services.AddScoped(typeof(IPipelineBehavior<,>), typeof(SecondBehavior<,>));
        });

        await provider.GetRequiredService<IMediator>().Send(new GetOrderSummaryQuery(Guid.NewGuid()));

        Assert.Equal(["first:before", "second:before", "second:after", "first:after"], calls);
    }

    [Fact]
    public async Task Request_without_a_handler_fails_clearly()
    {
        await using var provider = BuildProvider();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => provider.GetRequiredService<IMediator>().Send(new UnhandledRequest()));
    }

    private static ServiceProvider BuildProvider(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(TextWriter.Null);
        services.AddSingleton<OrderStore>();
        services.AddMediator(typeof(PlaceOrderCommand).Assembly);
        services.AddScoped<IValidator<PlaceOrderCommand>, PlaceOrderValidator>();
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        configure?.Invoke(services);

        // Root-provider resolution of scoped services is fine for these short-lived tests.
        return services.BuildServiceProvider();
    }

    private record UnhandledRequest : IRequest<int>;

    private class FirstBehavior<TRequest, TResponse>(List<string> calls) : IPipelineBehavior<TRequest, TResponse>
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
        {
            calls.Add("first:before");
            var response = await next();
            calls.Add("first:after");
            return response;
        }
    }

    private class SecondBehavior<TRequest, TResponse>(List<string> calls) : IPipelineBehavior<TRequest, TResponse>
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
        {
            calls.Add("second:before");
            var response = await next();
            calls.Add("second:after");
            return response;
        }
    }
}
