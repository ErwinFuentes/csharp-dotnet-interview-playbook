using DesignPatterns.Observer;

var orderService = new OrderService();

orderService.Subscribe(new InventoryObserver());
orderService.Subscribe(new EmailObserver());
var analyticsSubscription = orderService.Subscribe(new AnalyticsObserver());

Console.WriteLine("Placing order 1 (three observers subscribed):");
orderService.PlaceOrder("ana@example.com", [new OrderLine("BOOK-001", 2, 25.00m)]);

Console.WriteLine();
Console.WriteLine("Unsubscribing analytics, then placing order 2:");
analyticsSubscription.Dispose();
orderService.PlaceOrder("luis@example.com", [new OrderLine("MUG-007", 1, 12.50m)]);
