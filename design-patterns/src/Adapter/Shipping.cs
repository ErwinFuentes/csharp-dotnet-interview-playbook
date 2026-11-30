namespace DesignPatterns.Adapter;

public record Address(string RecipientName, string Street, string City, string PostalCode, string CountryCode);

public record Order(Guid Id, decimal WeightKg);

public record Shipment(string TrackingNumber, DateOnly EstimatedDelivery, decimal Cost);

/// <summary>
/// The target: the interface OUR application is designed around.
/// Clean types, kilograms, decimals, async, exceptions for failures.
/// </summary>
public interface IShippingService
{
    Task<Shipment> ShipAsync(Order order, Address destination, CancellationToken ct = default);
}

public class ShippingException(string message) : Exception(message);
