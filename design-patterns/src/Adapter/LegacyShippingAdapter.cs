using System.Globalization;
using DesignPatterns.Adapter.ThirdParty;

namespace DesignPatterns.Adapter;

/// <summary>
/// The adapter: implements OUR IShippingService by translating to and from
/// the third-party API. All the vendor's quirks live here and nowhere else,
/// so replacing the vendor means writing one new adapter.
/// </summary>
public class LegacyShippingAdapter(LegacyShippingApi legacyApi) : IShippingService
{
    private const double PoundsPerKilogram = 2.20462;

    public Task<Shipment> ShipAsync(Order order, Address destination, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var request = new LegacyShipmentRequest
        {
            Name = destination.RecipientName,
            AddressLine = destination.Street,
            Town = destination.City,
            Zip = destination.PostalCode,
            CountryIso = destination.CountryCode.ToUpperInvariant(),
            WeightLbs = (double)order.WeightKg * PoundsPerKilogram
        };

        // The vendor API is synchronous and fast (in-memory here). We return a
        // completed Task instead of wrapping it in Task.Run, which would only
        // burn a thread pool thread. A real network SDK should offer async methods.
        var response = legacyApi.CreateConsignment(request);

        if (response.StatusCode != 200)
            throw new ShippingException(TranslateError(response));

        var shipment = new Shipment(
            TrackingNumber: response.TrackingCode!,
            EstimatedDelivery: DateOnly.ParseExact(response.EtaYyyyMmDd!, "yyyyMMdd", CultureInfo.InvariantCulture),
            Cost: response.CostInCents / 100m);

        return Task.FromResult(shipment);
    }

    private static string TranslateError(LegacyShipmentResponse response) => response.ErrorText switch
    {
        "DEST_NOT_SERVICED" => "We can't ship to that country yet.",
        "BAD_WEIGHT" => "The package weight is outside the allowed range.",
        _ => $"Shipping provider error (status {response.StatusCode})."
    };
}
