namespace DesignPatterns.Adapter.ThirdParty;

// ---------------------------------------------------------------------------
// The adaptee: pretend this is a third-party SDK we can't change.
// Its conventions clash with ours: pounds instead of kilograms, cents instead
// of decimals, string dates, status codes instead of exceptions, and a
// synchronous API.
// ---------------------------------------------------------------------------

public class LegacyShipmentRequest
{
    public string? Name { get; set; }
    public string? AddressLine { get; set; }
    public string? Town { get; set; }
    public string? Zip { get; set; }
    public string? CountryIso { get; set; }
    public double WeightLbs { get; set; }
}

public class LegacyShipmentResponse
{
    public int StatusCode { get; set; }
    public string? TrackingCode { get; set; }
    public string? EtaYyyyMmDd { get; set; }
    public int CostInCents { get; set; }
    public string? ErrorText { get; set; }
}

public class LegacyShippingApi
{
    private static readonly string[] SupportedCountries = ["US", "CA", "MX"];
    private int _sequence;

    public LegacyShipmentResponse CreateConsignment(LegacyShipmentRequest request)
    {
        if (request.CountryIso is null || !SupportedCountries.Contains(request.CountryIso))
            return new LegacyShipmentResponse { StatusCode = 422, ErrorText = "DEST_NOT_SERVICED" };

        if (request.WeightLbs <= 0 || request.WeightLbs > 150)
            return new LegacyShipmentResponse { StatusCode = 400, ErrorText = "BAD_WEIGHT" };

        var sequence = Interlocked.Increment(ref _sequence);

        return new LegacyShipmentResponse
        {
            StatusCode = 200,
            TrackingCode = $"LGC{sequence:D8}",
            EtaYyyyMmDd = DateTime.UtcNow.AddDays(3).ToString("yyyyMMdd"),
            // 5.00 base + 2.00 per started pound
            CostInCents = 500 + 200 * (int)Math.Ceiling(request.WeightLbs)
        };
    }
}
