namespace DesignPatterns.Factory;

/// <summary>
/// A factory behind an interface: callers ask for "a notifier for this channel"
/// and never reference a concrete class. This is the form you'll usually see in
/// .NET code (compare IHttpClientFactory, ILoggerFactory), because the factory
/// itself can be injected and replaced in tests.
/// </summary>
public interface INotifierFactory
{
    INotifier Create(NotificationChannel channel);
}

public class NotifierFactory : INotifierFactory
{
    public INotifier Create(NotificationChannel channel) => channel switch
    {
        NotificationChannel.Email => new EmailNotifier(),
        NotificationChannel.Sms => new SmsNotifier(),
        NotificationChannel.Push => new PushNotifier(),
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, "Unknown notification channel.")
    };
}

/// <summary>A consumer that depends only on the factory abstraction.</summary>
public class OrderNotificationService(INotifierFactory factory)
{
    public string NotifyOrderShipped(Guid orderId, NotificationChannel preferredChannel, string recipient)
    {
        var notifier = factory.Create(preferredChannel);
        return notifier.Send(recipient, $"Your order {orderId.ToString()[..8]} has shipped.");
    }
}
