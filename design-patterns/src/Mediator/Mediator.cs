using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace DesignPatterns.Mediator;

// ---------------------------------------------------------------------------
// A minimal mediator, in the style of MediatR. Callers send a request object;
// the mediator finds the ONE handler for it and runs it through a pipeline of
// behaviors (logging, validation...). Callers never reference handlers directly.
// ---------------------------------------------------------------------------

/// <summary>Marker for a request (command or query) that produces a TResponse.</summary>
public interface IRequest<TResponse>;

public interface IRequestHandler<in TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, CancellationToken ct);
}

public delegate Task<TResponse> RequestHandlerDelegate<TResponse>();

/// <summary>Cross-cutting step that wraps every handler (like ASP.NET Core middleware).</summary>
public interface IPipelineBehavior<in TRequest, TResponse>
{
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct);
}

public interface IMediator
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default);
}

public class Mediator(IServiceProvider serviceProvider) : IMediator
{
    // Building the generic wrapper type uses reflection, so cache one per (request, response) pair.
    private static readonly ConcurrentDictionary<(Type Request, Type Response), object> Wrappers = new();

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var wrapper = (RequestHandlerWrapper<TResponse>)Wrappers.GetOrAdd((request.GetType(), typeof(TResponse)), key =>
            Activator.CreateInstance(typeof(RequestHandlerWrapper<,>).MakeGenericType(key.Request, key.Response))!);

        return wrapper.Handle(request, serviceProvider, ct);
    }

    // The caller only knows TResponse; the wrapper recovers the concrete TRequest type
    // so the right IRequestHandler<TRequest, TResponse> can be resolved from DI.
    private abstract class RequestHandlerWrapper<TResponse>
    {
        public abstract Task<TResponse> Handle(IRequest<TResponse> request, IServiceProvider sp, CancellationToken ct);
    }

    private sealed class RequestHandlerWrapper<TRequest, TResponse> : RequestHandlerWrapper<TResponse>
        where TRequest : IRequest<TResponse>
    {
        public override Task<TResponse> Handle(IRequest<TResponse> request, IServiceProvider sp, CancellationToken ct)
        {
            var typedRequest = (TRequest)request;
            var handler = sp.GetRequiredService<IRequestHandler<TRequest, TResponse>>();

            RequestHandlerDelegate<TResponse> next = () => handler.Handle(typedRequest, ct);

            // Wrap from the inside out, so the first registered behavior runs first.
            foreach (var behavior in sp.GetServices<IPipelineBehavior<TRequest, TResponse>>().Reverse())
            {
                var inner = next;
                next = () => behavior.Handle(typedRequest, inner, ct);
            }

            return next();
        }
    }
}

public static class MediatorServiceCollectionExtensions
{
    /// <summary>Registers the mediator and every IRequestHandler found in the assembly.</summary>
    public static IServiceCollection AddMediator(this IServiceCollection services, Assembly assembly)
    {
        services.AddScoped<IMediator, Mediator>();

        var handlers =
            from type in assembly.GetTypes()
            where type is { IsAbstract: false, IsInterface: false }
            from contract in type.GetInterfaces()
            where contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)
            select (contract, type);

        foreach (var (contract, type) in handlers)
            services.AddScoped(contract, type);

        return services;
    }
}
