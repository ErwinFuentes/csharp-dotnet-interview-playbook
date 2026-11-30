using DesignPatterns.Factory;

var orderId = Guid.NewGuid();

Console.WriteLine("Factory behind an interface (what you'll typically see in .NET):");
var service = new OrderNotificationService(new NotifierFactory());
Console.WriteLine(service.NotifyOrderShipped(orderId, NotificationChannel.Email, "ana@example.com"));
Console.WriteLine(service.NotifyOrderShipped(orderId, NotificationChannel.Sms, "+1-555-0100"));
Console.WriteLine(service.NotifyOrderShipped(orderId, NotificationChannel.Push, "device-42"));

Console.WriteLine();
Console.WriteLine("Classic GoF Factory Method (subclasses decide what to create):");
OrderConfirmationSender[] senders = [new EmailConfirmationSender(), new SmsConfirmationSender()];
Console.WriteLine(senders[0].SendConfirmation(orderId, "ana@example.com"));
Console.WriteLine(senders[1].SendConfirmation(orderId, "+1-555-0100"));
