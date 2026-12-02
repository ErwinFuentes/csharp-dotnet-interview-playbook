namespace DesignPatterns.Builder;

/// <summary>
/// The builder: collects the parts of an order step by step with a fluent API,
/// then Build() validates everything at once and creates the immutable Order.
/// </summary>
public class OrderBuilder
{
    public const decimal StandardShipping = 5.00m;
    public const decimal ExpressShipping = 15.00m;
    public const decimal FreeShippingThreshold = 100m;
    public const int MaxGiftMessageLength = 200;

    private static readonly Dictionary<string, decimal> PercentDiscountCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["WELCOME10"] = 0.10m,
        ["VIP20"] = 0.20m
    };

    private const string FreeShippingCode = "FREESHIP";

    private readonly List<OrderLine> _lines = [];
    private string? _customerEmail;
    private Address? _shippingAddress;
    private ShippingSpeed _shippingSpeed = ShippingSpeed.Standard;
    private string? _discountCode;
    private string? _giftMessage;

    public OrderBuilder ForCustomer(string email)
    {
        _customerEmail = email;
        return this;
    }

    public OrderBuilder AddLine(string sku, int quantity, decimal unitPrice)
    {
        _lines.Add(new OrderLine(sku, quantity, unitPrice));
        return this;
    }

    public OrderBuilder ShipTo(Address address)
    {
        _shippingAddress = address;
        return this;
    }

    public OrderBuilder WithExpressShipping()
    {
        _shippingSpeed = ShippingSpeed.Express;
        return this;
    }

    public OrderBuilder WithDiscountCode(string code)
    {
        _discountCode = code;
        return this;
    }

    public OrderBuilder AsGift(string message)
    {
        _giftMessage = message;
        return this;
    }

    public Order Build()
    {
        var errors = Validate();
        if (errors.Count > 0)
            throw new OrderValidationException(errors);

        var subtotal = _lines.Sum(l => l.Subtotal);

        var discount = _discountCode is not null && PercentDiscountCodes.TryGetValue(_discountCode, out var percent)
            ? Math.Round(subtotal * percent, 2)
            : 0m;

        var shippingCost = CalculateShipping(subtotal);

        // Copy the lines so later changes to this builder can't affect the built order,
        // and wrap them read-only so callers can't cast back to List<T> and mutate them.
        return new Order(_customerEmail!, _lines.ToList().AsReadOnly(), _shippingAddress!, _shippingSpeed,
            _discountCode, discount, shippingCost, _giftMessage);
    }

    private decimal CalculateShipping(decimal subtotal)
    {
        if (_shippingSpeed == ShippingSpeed.Express)
            return ExpressShipping;

        var freeShipping = subtotal >= FreeShippingThreshold
            || string.Equals(_discountCode, FreeShippingCode, StringComparison.OrdinalIgnoreCase);

        return freeShipping ? 0m : StandardShipping;
    }

    private List<string> Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(_customerEmail) || !_customerEmail.Contains('@'))
            errors.Add("A valid customer email is required.");

        if (_lines.Count == 0)
            errors.Add("An order needs at least one line.");

        if (_lines.Any(l => l.Quantity <= 0 || l.UnitPrice < 0))
            errors.Add("Quantities must be positive and prices can't be negative.");

        if (_shippingAddress is null)
            errors.Add("A shipping address is required.");

        if (_discountCode is not null
            && !PercentDiscountCodes.ContainsKey(_discountCode)
            && !string.Equals(_discountCode, FreeShippingCode, StringComparison.OrdinalIgnoreCase))
            errors.Add($"Discount code '{_discountCode}' is not valid.");

        if (_giftMessage is { Length: > MaxGiftMessageLength })
            errors.Add($"Gift messages are limited to {MaxGiftMessageLength} characters.");

        return errors;
    }
}
