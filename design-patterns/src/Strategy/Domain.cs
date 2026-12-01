namespace DesignPatterns.Strategy;

public record Order(Guid Id, decimal Total);

public record PaymentResult(string Method, decimal Amount, decimal Fee)
{
    public decimal TotalCharged => Amount + Fee;
}
