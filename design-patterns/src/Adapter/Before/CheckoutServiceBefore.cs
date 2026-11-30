using DesignPatterns.Adapter.ThirdParty;

namespace DesignPatterns.Adapter.Before;

/// <summary>
/// The code smell: business code talks to the vendor SDK directly.
/// Unit conversions, status codes, and string dates leak into checkout logic,
/// the same translation gets copied wherever shipping is needed, and switching
/// vendors means touching every one of those places.
/// </summary>
public class CheckoutServiceBefore(LegacyShippingApi legacyApi)
{
    public string Checkout(Order order, Address destination)
    {
        var response = legacyApi.CreateConsignment(new LegacyShipmentRequest
        {
            Name = destination.RecipientName,
            AddressLine = destination.Street,
            Town = destination.City,
            Zip = destination.PostalCode,
            CountryIso = destination.CountryCode,
            WeightLbs = (double)order.WeightKg * 2.20462
        });

        if (response.StatusCode != 200)
            return "Shipping failed: " + response.ErrorText;

        return $"Shipped with {response.TrackingCode}, cost {response.CostInCents / 100m}";
    }
}
