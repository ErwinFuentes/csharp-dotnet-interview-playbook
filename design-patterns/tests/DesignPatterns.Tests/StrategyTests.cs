using DesignPatterns.Strategy;

namespace DesignPatterns.Tests;

public class StrategyTests
{
    private static readonly Order Order = new(Guid.NewGuid(), Total: 100m);

    private readonly PaymentProcessor _processor =
        new([new CardPayment(), new PayPalPayment(), new BankTransferPayment()]);

    [Theory]
    [InlineData("card", 3.20)]
    [InlineData("paypal", 3.98)]
    [InlineData("bank-transfer", 0.00)]
    [InlineData("CARD", 3.20)] // method lookup is case-insensitive
    public void Process_uses_the_strategy_for_the_requested_method(string method, decimal expectedFee)
    {
        var result = _processor.Process(Order, method);

        Assert.Equal(expectedFee, result.Fee);
        Assert.Equal(100m + expectedFee, result.TotalCharged);
    }

    [Fact]
    public void Process_throws_for_unknown_method()
    {
        Assert.Throws<NotSupportedException>(() => _processor.Process(Order, "bitcoin"));
    }

    [Fact]
    public void Strategy_specific_rules_stay_inside_the_strategy()
    {
        var smallOrder = Order with { Total = 10m };

        Assert.Throws<InvalidOperationException>(() => _processor.Process(smallOrder, "bank-transfer"));
    }

    [Fact]
    public void New_strategy_can_be_added_without_changing_the_processor()
    {
        var processor = new PaymentProcessor([new CardPayment(), new FreePayment()]);

        var result = processor.Process(Order, "free");

        Assert.Equal(0m, result.Fee);
    }

    private class FreePayment : IPaymentStrategy
    {
        public string Method => "free";

        public PaymentResult Pay(Order order) => new(Method, order.Total, 0m);
    }
}
