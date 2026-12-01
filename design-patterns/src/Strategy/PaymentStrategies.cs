namespace DesignPatterns.Strategy;

/// <summary>The strategy: one interchangeable algorithm for paying an order.</summary>
public interface IPaymentStrategy
{
    string Method { get; }

    PaymentResult Pay(Order order);
}

public class CardPayment : IPaymentStrategy
{
    public string Method => "card";

    public PaymentResult Pay(Order order) =>
        new(Method, order.Total, Math.Round(order.Total * 0.029m + 0.30m, 2));
}

public class PayPalPayment : IPaymentStrategy
{
    public string Method => "paypal";

    public PaymentResult Pay(Order order) =>
        new(Method, order.Total, Math.Round(order.Total * 0.0349m + 0.49m, 2));
}

public class BankTransferPayment : IPaymentStrategy
{
    public const decimal MinimumAmount = 50m;

    public string Method => "bank-transfer";

    public PaymentResult Pay(Order order)
    {
        if (order.Total < MinimumAmount)
            throw new InvalidOperationException($"Bank transfers require a minimum of {MinimumAmount}.");

        return new(Method, order.Total, 0m);
    }
}
