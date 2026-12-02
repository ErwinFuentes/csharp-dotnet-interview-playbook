namespace DesignPatterns.ChainOfResponsibility;

/// <summary>Calls the rest of the chain.</summary>
public delegate Task<CheckResult> OrderCheckDelegate(OrderCheckContext context);

/// <summary>
/// A handler in the chain. Each check either rejects the order (short-circuits by
/// NOT calling next) or passes it along. Same shape as ASP.NET Core middleware:
/// Task InvokeAsync(HttpContext context, RequestDelegate next).
/// </summary>
public interface IOrderCheck
{
    Task<CheckResult> CheckAsync(OrderCheckContext context, OrderCheckDelegate next);
}

public class NotEmptyCheck : IOrderCheck
{
    public Task<CheckResult> CheckAsync(OrderCheckContext context, OrderCheckDelegate next)
    {
        context.ExecutedChecks.Add(nameof(NotEmptyCheck));

        if (context.Order.Lines.Count == 0 || context.Order.Lines.Any(l => l.Quantity <= 0))
            return Task.FromResult(CheckResult.Rejected(nameof(NotEmptyCheck), "The order has no valid lines."));

        return next(context);
    }
}

public interface IInventory
{
    int GetAvailable(string sku);
}

public class StockCheck(IInventory inventory) : IOrderCheck
{
    public Task<CheckResult> CheckAsync(OrderCheckContext context, OrderCheckDelegate next)
    {
        context.ExecutedChecks.Add(nameof(StockCheck));

        foreach (var line in context.Order.Lines)
        {
            var available = inventory.GetAvailable(line.Sku);
            if (line.Quantity > available)
                return Task.FromResult(CheckResult.Rejected(nameof(StockCheck),
                    $"Only {available} of {line.Sku} in stock."));
        }

        return next(context);
    }
}

public class FraudCheck : IOrderCheck
{
    public const decimal NewCustomerLimit = 1_000m;

    public async Task<CheckResult> CheckAsync(OrderCheckContext context, OrderCheckDelegate next)
    {
        context.ExecutedChecks.Add(nameof(FraudCheck));

        // In real life this calls an external fraud-scoring API: slow and costly,
        // which is why it runs AFTER the cheap local checks.
        await Task.Delay(10, context.CancellationToken);

        if (context.Order.Customer.IsNew && context.Order.Total > NewCustomerLimit)
            return CheckResult.Rejected(nameof(FraudCheck),
                $"New customers are limited to {NewCustomerLimit:0} per order; sent to manual review.");

        return await next(context);
    }
}

public class CreditLimitCheck : IOrderCheck
{
    public Task<CheckResult> CheckAsync(OrderCheckContext context, OrderCheckDelegate next)
    {
        context.ExecutedChecks.Add(nameof(CreditLimitCheck));

        var customer = context.Order.Customer;
        if (customer.OutstandingBalance + context.Order.Total > customer.CreditLimit)
            return Task.FromResult(CheckResult.Rejected(nameof(CreditLimitCheck), "Credit limit exceeded."));

        return next(context);
    }
}
