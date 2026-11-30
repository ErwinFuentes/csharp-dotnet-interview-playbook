using DesignPatterns.Adapter;
using DesignPatterns.Adapter.ThirdParty;

// The application depends only on IShippingService.
var shipping = new LegacyShippingAdapter(new LegacyShippingApi());

var order = new Order(Guid.NewGuid(), WeightKg: 2.5m);

var shipment = await shipping.ShipAsync(order,
    new Address("Ana Lopez", "100 Main St", "Austin", "78701", "us"));

Console.WriteLine($"Shipped! Tracking {shipment.TrackingNumber}, " +
                  $"arrives {shipment.EstimatedDelivery:yyyy-MM-dd}, cost {shipment.Cost:0.00}");

try
{
    await shipping.ShipAsync(order, new Address("Hans Muller", "1 Hauptstr.", "Berlin", "10115", "DE"));
}
catch (ShippingException ex)
{
    Console.WriteLine($"Shipping to Germany failed: {ex.Message}");
}
