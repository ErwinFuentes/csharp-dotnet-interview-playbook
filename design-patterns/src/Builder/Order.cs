namespace DesignPatterns.Builder;

public record Address(string Street, string City, string PostalCode, string CountryCode);

public record OrderLine(string Sku, int Quantity, decimal UnitPrice)
{
    public decimal Subtotal => Quantity * UnitPrice;
}

public enum ShippingSpeed
{
    Standard,
    Express
}

/// <summary>
/// The product: an immutable, always-valid order. Its constructor is internal,
/// so outside this assembly the only way to create one is through OrderBuilder,
/// which guarantees every rule has been checked.
/// </summary>
public class Order
{
    internal Order(
        string customerEmail,
        IReadOnlyList<OrderLine> lines,
        Address shippingAddress,
        ShippingSpeed shippingSpeed,
        string? discountCode,
        decimal discount,
        decimal shippingCost,
        string? giftMessage)
    {
        CustomerEmail = customerEmail;
        Lines = lines;
        ShippingAddress = shippingAddress;
        ShippingSpeed = shippingSpeed;
        DiscountCode = discountCode;
        Discount = discount;
        ShippingCost = shippingCost;
        GiftMessage = giftMessage;
    }

    public Guid Id { get; } = Guid.NewGuid();
    public string CustomerEmail { get; }
    public IReadOnlyList<OrderLine> Lines { get; }
    public Address ShippingAddress { get; }
    public ShippingSpeed ShippingSpeed { get; }
    public string? DiscountCode { get; }
    public decimal Discount { get; }
    public decimal ShippingCost { get; }
    public string? GiftMessage { get; }

    public decimal Subtotal => Lines.Sum(l => l.Subtotal);
    public decimal Total => Subtotal - Discount + ShippingCost;
}

public class OrderValidationException(IReadOnlyList<string> errors)
    : Exception("Invalid order: " + string.Join(" ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
