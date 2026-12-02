using System.Diagnostics;

namespace DesignPatterns.Mediator;

public interface IValidator<in T>
{
    IEnumerable<string> Validate(T instance);
}

public class RequestValidationException(IReadOnlyList<string> errors)
    : Exception("Validation failed: " + string.Join(" ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}

/// <summary>Logs every request and how long it took. Written once, applies to all handlers.</summary>
public class LoggingBehavior<TRequest, TResponse>(TextWriter log) : IPipelineBehavior<TRequest, TResponse>
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var response = await next();
            log.WriteLine($"  [log] {typeof(TRequest).Name} handled in {stopwatch.ElapsedMilliseconds} ms");
            return response;
        }
        catch (Exception ex)
        {
            log.WriteLine($"  [log] {typeof(TRequest).Name} failed after {stopwatch.ElapsedMilliseconds} ms: {ex.GetType().Name}");
            throw;
        }
    }
}

/// <summary>Runs all validators for the request; the handler only runs if they pass.</summary>
public class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var errors = validators.SelectMany(v => v.Validate(request)).ToList();
        if (errors.Count > 0)
            throw new RequestValidationException(errors);

        return next();
    }
}
