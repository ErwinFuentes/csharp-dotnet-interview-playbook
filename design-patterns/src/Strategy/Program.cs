using DesignPatterns.Strategy;

// In a real app these come from DI:
//   services.AddSingleton<IPaymentStrategy, CardPayment>();
//   services.AddSingleton<IPaymentStrategy, PayPalPayment>();
//   services.AddSingleton<IPaymentStrategy, BankTransferPayment>();
//   services.AddSingleton<PaymentProcessor>();
var processor = new PaymentProcessor(
[
    new CardPayment(),
    new PayPalPayment(),
    new BankTransferPayment()
]);

var order = new Order(Guid.NewGuid(), Total: 120.00m);

Console.WriteLine($"Order total: {order.Total:0.00}");
Console.WriteLine();

foreach (var method in processor.SupportedMethods)
{
    var result = processor.Process(order, method);
    Console.WriteLine($"{result.Method,-14} fee {result.Fee,6:0.00}   charged {result.TotalCharged,7:0.00}");
}
