namespace DesignPatterns.Factory;

/// <summary>
/// The classic GoF Factory Method: the base class defines the workflow and
/// subclasses decide which product to create by overriding CreateNotifier().
/// Useful when the creation decision belongs to a type hierarchy rather than
/// to a runtime value.
/// </summary>
public abstract class OrderConfirmationSender
{
    // The factory method
    protected abstract INotifier CreateNotifier();

    public string SendConfirmation(Guid orderId, string recipient)
    {
        var notifier = CreateNotifier();
        return notifier.Send(recipient, $"Thanks! Order {orderId.ToString()[..8]} is confirmed.");
    }
}

public class EmailConfirmationSender : OrderConfirmationSender
{
    protected override INotifier CreateNotifier() => new EmailNotifier();
}

public class SmsConfirmationSender : OrderConfirmationSender
{
    protected override INotifier CreateNotifier() => new SmsNotifier();
}
