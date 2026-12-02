namespace DesignPatterns.Builder.Before;

/// <summary>
/// The code smell, two ways:
///
/// 1. A "telescoping" constructor with many parameters, several optional:
///      new OrderBefore("ana@example.com", lines, address, null, true, null, "VIP20")
///    Which argument is which? Swapping two strings compiles fine and silently breaks.
///
/// 2. Public setters: callers can create a half-filled order (no address, no lines)
///    and nothing stops it from being saved. Validation ends up duplicated wherever
///    orders are created.
/// </summary>
public class OrderBefore
{
    public OrderBefore(
        string customerEmail,
        List<OrderLine> lines,
        Address? shippingAddress = null,
        string? giftMessage = null,
        bool express = false,
        string? notes = null,
        string? discountCode = null)
    {
        CustomerEmail = customerEmail;
        Lines = lines;
        ShippingAddress = shippingAddress;
        GiftMessage = giftMessage;
        Express = express;
        Notes = notes;
        DiscountCode = discountCode;
    }

    public string CustomerEmail { get; set; }
    public List<OrderLine> Lines { get; set; }
    public Address? ShippingAddress { get; set; }
    public string? GiftMessage { get; set; }
    public bool Express { get; set; }
    public string? Notes { get; set; }
    public string? DiscountCode { get; set; }
}
