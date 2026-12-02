namespace DesignPatterns.ChainOfResponsibility.Before;

/// <summary>
/// The code smell: every rule lives in one method that keeps growing.
/// Rules can't be reordered, reused, enabled per country/tenant, or tested
/// in isolation, and adding a rule means editing (and re-testing) all of it.
/// </summary>
public class OrderValidatorBefore(IInventory inventory)
{
    public async Task<CheckResult> ValidateAsync(Order order)
    {
        if (order.Lines.Count == 0 || order.Lines.Any(l => l.Quantity <= 0))
            return CheckResult.Rejected("NotEmpty", "The order has no valid lines.");

        foreach (var line in order.Lines)
        {
            if (line.Quantity > inventory.GetAvailable(line.Sku))
                return CheckResult.Rejected("Stock", $"Not enough {line.Sku}.");
        }

        await Task.Delay(10); // fraud API
        if (order.Customer.IsNew && order.Total > 1_000m)
            return CheckResult.Rejected("Fraud", "Manual review.");

        if (order.Customer.OutstandingBalance + order.Total > order.Customer.CreditLimit)
            return CheckResult.Rejected("Credit", "Credit limit exceeded.");

        // ... next month: country restrictions, age-restricted products, coupon abuse...
        return CheckResult.Approved;
    }
}
