using DesignPatterns.Adapter;
using DesignPatterns.Adapter.ThirdParty;

namespace DesignPatterns.Tests;

public class AdapterTests
{
    private static readonly Address UsAddress = new("Ana Lopez", "100 Main St", "Austin", "78701", "us");

    private readonly IShippingService _shipping = new LegacyShippingAdapter(new LegacyShippingApi());

    [Fact]
    public async Task Adapter_translates_units_and_types_from_the_legacy_api()
    {
        // 2.5 kg = 5.51 lb -> 6 started pounds -> 500 + 6 * 200 = 1700 cents
        var shipment = await _shipping.ShipAsync(new Order(Guid.NewGuid(), 2.5m), UsAddress);

        Assert.Equal(17.00m, shipment.Cost);
        Assert.StartsWith("LGC", shipment.TrackingNumber);
        Assert.True(shipment.EstimatedDelivery > DateOnly.FromDateTime(DateTime.UtcNow));
    }

    [Fact]
    public async Task Adapter_turns_legacy_status_codes_into_exceptions()
    {
        var germany = UsAddress with { CountryCode = "DE" };

        var ex = await Assert.ThrowsAsync<ShippingException>(
            () => _shipping.ShipAsync(new Order(Guid.NewGuid(), 1m), germany));

        Assert.Equal("We can't ship to that country yet.", ex.Message);
    }

    [Fact]
    public async Task Adapter_rejects_invalid_weight()
    {
        await Assert.ThrowsAsync<ShippingException>(
            () => _shipping.ShipAsync(new Order(Guid.NewGuid(), 0m), UsAddress));
    }

    [Fact]
    public async Task Adapter_honors_cancellation()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _shipping.ShipAsync(new Order(Guid.NewGuid(), 1m), UsAddress, cts.Token));
    }
}
