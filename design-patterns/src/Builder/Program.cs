using DesignPatterns.Builder;

var home = new Address("100 Main St", "Austin", "78701", "US");

var order = new OrderBuilder()
    .ForCustomer("ana@example.com")
    .AddLine("BOOK-001", 2, 25.00m)
    .AddLine("MUG-007", 1, 12.50m)
    .ShipTo(home)
    .WithDiscountCode("WELCOME10")
    .AsGift("Happy birthday!")
    .Build();

Print("Gift order with discount", order);

var express = new OrderBuilder()
    .ForCustomer("luis@example.com")
    .AddLine("LAMP-042", 3, 40.00m)
    .ShipTo(home)
    .WithExpressShipping()
    .Build();

Print("Express order (no free shipping)", express);

// Build() reports every problem at once instead of failing on the first one.
try
{
    new OrderBuilder()
        .ForCustomer("not-an-email")
        .WithDiscountCode("FAKE50")
        .Build();
}
catch (OrderValidationException ex)
{
    Console.WriteLine("Invalid order rejected:");
    foreach (var error in ex.Errors)
        Console.WriteLine($"  - {error}");
}

static void Print(string title, Order order)
{
    Console.WriteLine($"{title}:");
    Console.WriteLine($"  subtotal {order.Subtotal,7:0.00}");
    Console.WriteLine($"  discount {-order.Discount,7:0.00}  ({order.DiscountCode ?? "none"})");
    Console.WriteLine($"  shipping {order.ShippingCost,7:0.00}  ({order.ShippingSpeed})");
    Console.WriteLine($"  total    {order.Total,7:0.00}");
    if (order.GiftMessage is not null)
        Console.WriteLine($"  gift message: \"{order.GiftMessage}\"");
    Console.WriteLine();
}
