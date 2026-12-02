namespace DesignPatterns.ChainOfResponsibility;

/// <summary>
/// Links the checks into a chain, in the order they are given, exactly like
/// ASP.NET Core builds its middleware pipeline from app.Use(...) calls.
/// The client just calls ValidateAsync and doesn't know how many checks exist.
/// </summary>
public class OrderValidationPipeline
{
    private readonly OrderCheckDelegate _pipeline;

    public OrderValidationPipeline(IEnumerable<IOrderCheck> checks)
    {
        // The end of the chain: every check passed.
        OrderCheckDelegate pipeline = _ => Task.FromResult(CheckResult.Approved);

        // Build from the last check to the first, so the first check runs first.
        foreach (var check in checks.Reverse())
        {
            var next = pipeline;
            pipeline = context => check.CheckAsync(context, next);
        }

        _pipeline = pipeline;
    }

    public Task<CheckResult> ValidateAsync(OrderCheckContext context) => _pipeline(context);
}
