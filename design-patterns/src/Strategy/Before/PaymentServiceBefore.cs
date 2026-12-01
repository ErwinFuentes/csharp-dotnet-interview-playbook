namespace DesignPatterns.Strategy.Before;

/// <summary>
/// The code smell: every payment method lives in one switch.
/// Adding a method means editing (and re-testing) this class, so it
/// violates the Open/Closed Principle and keeps growing.
/// </summary>
public class PaymentServiceBefore
{
    public PaymentResult Pay(Order order, string method)
    {
        switch (method)
        {
            case "card":
                return new PaymentResult("card", order.Total, Math.Round(order.Total * 0.029m + 0.30m, 2));
            case "paypal":
                return new PaymentResult("paypal", order.Total, Math.Round(order.Total * 0.0349m + 0.49m, 2));
            case "bank-transfer":
                if (order.Total < 50m)
                    throw new InvalidOperationException("Bank transfers require a minimum of 50.");
                return new PaymentResult("bank-transfer", order.Total, 0m);
            default:
                throw new NotSupportedException($"Payment method '{method}' is not supported.");
        }
    }
}
