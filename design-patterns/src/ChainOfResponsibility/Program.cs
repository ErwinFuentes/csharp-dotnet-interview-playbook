using DesignPatterns.ChainOfResponsibility;

var inventory = new DictionaryInventory(new() { ["BOOK-001"] = 10, ["LAMP-042"] = 1 });

// Cheap, local checks first; the slow external fraud check only runs if they pass.
// With DI: register each IOrderCheck in this order and inject IEnumerable<IOrderCheck>.
var pipeline = new OrderValidationPipeline(
[
    new NotEmptyCheck(),
    new StockCheck(inventory),
    new FraudCheck(),
    new CreditLimitCheck()
]);

var regular = new Customer("C-1", IsNew: false, CreditLimit: 5_000m, OutstandingBalance: 200m);
var newcomer = new Customer("C-2", IsNew: true, CreditLimit: 5_000m, OutstandingBalance: 0m);
var indebted = new Customer("C-3", IsNew: false, CreditLimit: 1_000m, OutstandingBalance: 980m);

await RunAsync("Valid order", new Order(regular, [new("BOOK-001", 2, 25m)]));
await RunAsync("Out of stock", new Order(regular, [new("LAMP-042", 3, 40m)]));
await RunAsync("Big first order", new Order(newcomer, [new("BOOK-001", 10, 150m)]));
await RunAsync("Over credit limit", new Order(indebted, [new("BOOK-001", 1, 25m)]));

async Task RunAsync(string title, Order order)
{
    var context = new OrderCheckContext(order);
    var result = await pipeline.ValidateAsync(context);

    var outcome = result.IsApproved ? "APPROVED" : $"REJECTED by {result.FailedCheck}: {result.Reason}";
    Console.WriteLine($"{title,-18} {outcome}");
    Console.WriteLine($"{"",-18} checks run: {string.Join(" -> ", context.ExecutedChecks)}");
}

class DictionaryInventory(Dictionary<string, int> stock) : IInventory
{
    public int GetAvailable(string sku) => stock.GetValueOrDefault(sku);
}
