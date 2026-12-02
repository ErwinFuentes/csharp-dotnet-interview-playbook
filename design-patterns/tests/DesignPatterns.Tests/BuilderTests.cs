using DesignPatterns.Builder;

namespace DesignPatterns.Tests;

public class BuilderTests
{
    private static readonly Address Home = new("100 Main St", "Austin", "78701", "US");

    /// <summary>
    /// A "test data builder": a builder pre-filled with valid defaults, so each test
    /// only states the detail it cares about.
    /// </summary>
    private static OrderBuilder AValidOrder() => new OrderBuilder()
        .ForCustomer("ana@example.com")
        .AddLine("BOOK-001", 2, 25.00m)
        .ShipTo(Home);

    [Fact]
    public void Builds_an_order_with_calculated_totals()
    {
        var order = AValidOrder().Build();

        Assert.Equal(50.00m, order.Subtotal);
        Assert.Equal(OrderBuilder.StandardShipping, order.ShippingCost);
        Assert.Equal(55.00m, order.Total);
    }

    [Theory]
    [InlineData("WELCOME10", 5.00)]
    [InlineData("vip20", 10.00)] // codes are case-insensitive
    public void Percentage_discount_codes_are_applied(string code, decimal expectedDiscount)
    {
        var order = AValidOrder().WithDiscountCode(code).Build();

        Assert.Equal(expectedDiscount, order.Discount);
    }

    [Fact]
    public void Standard_shipping_is_free_over_the_threshold_or_with_FREESHIP()
    {
        Assert.Equal(0m, AValidOrder().AddLine("LAMP-042", 2, 40m).Build().ShippingCost); // 130 >= 100
        Assert.Equal(0m, AValidOrder().WithDiscountCode("FREESHIP").Build().ShippingCost);
    }

    [Fact]
    public void Express_shipping_is_never_free()
    {
        var order = AValidOrder().AddLine("LAMP-042", 5, 40m).WithExpressShipping().Build();

        Assert.Equal(OrderBuilder.ExpressShipping, order.ShippingCost);
    }

    [Fact]
    public void Build_reports_all_errors_at_once()
    {
        var ex = Assert.Throws<OrderValidationException>(() =>
            new OrderBuilder().ForCustomer("not-an-email").WithDiscountCode("FAKE50").Build());

        Assert.Equal(4, ex.Errors.Count); // email, no lines, no address, bad code
    }

    [Fact]
    public void Gift_message_length_is_validated()
    {
        Assert.Throws<OrderValidationException>(() =>
            AValidOrder().AsGift(new string('x', OrderBuilder.MaxGiftMessageLength + 1)).Build());
    }

    [Fact]
    public void Built_order_is_not_affected_by_later_builder_changes()
    {
        var builder = AValidOrder();
        var order = builder.Build();

        builder.AddLine("MUG-007", 1, 12.50m);

        Assert.Single(order.Lines);
    }

    [Fact]
    public void Built_order_lines_cannot_be_mutated_through_a_cast()
    {
        var order = AValidOrder().Build();

        Assert.IsNotType<List<OrderLine>>(order.Lines);
        Assert.Throws<NotSupportedException>(() =>
            ((IList<OrderLine>)order.Lines).Add(new OrderLine("MUG-007", 1, 12.50m)));
    }
}
