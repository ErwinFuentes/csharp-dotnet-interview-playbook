using DesignPatterns.ChainOfResponsibility;

namespace DesignPatterns.Tests;

public class ChainOfResponsibilityTests
{
    private static readonly Customer Regular = new("C-1", IsNew: false, CreditLimit: 5_000m, OutstandingBalance: 0m);

    private readonly FakeInventory _inventory = new() { ["BOOK-001"] = 10, ["LAMP-042"] = 1 };

    private OrderValidationPipeline DefaultPipeline() =>
        new([new NotEmptyCheck(), new StockCheck(_inventory), new FraudCheck(), new CreditLimitCheck()]);

    [Fact]
    public async Task Valid_order_passes_through_every_check()
    {
        var context = new OrderCheckContext(new Order(Regular, [new("BOOK-001", 2, 25m)]));

        var result = await DefaultPipeline().ValidateAsync(context);

        Assert.True(result.IsApproved);
        Assert.Equal(["NotEmptyCheck", "StockCheck", "FraudCheck", "CreditLimitCheck"], context.ExecutedChecks);
    }

    [Fact]
    public async Task A_rejection_short_circuits_the_rest_of_the_chain()
    {
        var context = new OrderCheckContext(new Order(Regular, [new("LAMP-042", 3, 40m)]));

        var result = await DefaultPipeline().ValidateAsync(context);

        Assert.False(result.IsApproved);
        Assert.Equal(nameof(StockCheck), result.FailedCheck);
        Assert.DoesNotContain(nameof(FraudCheck), context.ExecutedChecks); // the slow check never ran
    }

    [Theory]
    [InlineData(true, 1_500, nameof(FraudCheck))]        // new customer, big order
    [InlineData(false, 6_000, nameof(CreditLimitCheck))] // regular customer over the limit
    public async Task Each_check_rejects_its_own_case(bool isNew, decimal unitPrice, string expectedCheck)
    {
        var customer = Regular with { IsNew = isNew };
        var context = new OrderCheckContext(new Order(customer, [new("BOOK-001", 1, unitPrice)]));

        var result = await DefaultPipeline().ValidateAsync(context);

        Assert.Equal(expectedCheck, result.FailedCheck);
    }

    [Fact]
    public async Task New_checks_can_be_added_without_changing_the_pipeline()
    {
        var pipeline = new OrderValidationPipeline([new NotEmptyCheck(), new BlockedCustomerCheck("C-1")]);

        var result = await pipeline.ValidateAsync(new OrderCheckContext(new Order(Regular, [new("BOOK-001", 1, 25m)])));

        Assert.Equal(nameof(BlockedCustomerCheck), result.FailedCheck);
    }

    [Fact]
    public async Task Order_of_the_chain_decides_which_check_runs_first()
    {
        var context = new OrderCheckContext(new Order(Regular, []));
        var reversed = new OrderValidationPipeline([new CreditLimitCheck(), new NotEmptyCheck()]);

        await reversed.ValidateAsync(context);

        Assert.Equal(["CreditLimitCheck", "NotEmptyCheck"], context.ExecutedChecks);
    }

    [Fact]
    public async Task Cancellation_flows_through_the_chain()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var context = new OrderCheckContext(new Order(Regular, [new("BOOK-001", 1, 25m)]), cts.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => DefaultPipeline().ValidateAsync(context));
    }

    private class FakeInventory : Dictionary<string, int>, IInventory
    {
        public int GetAvailable(string sku) => this.GetValueOrDefault(sku);
    }

    private class BlockedCustomerCheck(string blockedId) : IOrderCheck
    {
        public Task<CheckResult> CheckAsync(OrderCheckContext context, OrderCheckDelegate next) =>
            context.Order.Customer.Id == blockedId
                ? Task.FromResult(CheckResult.Rejected(nameof(BlockedCustomerCheck), "Customer is blocked."))
                : next(context);
    }
}
