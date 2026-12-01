namespace DesignPatterns.Factory.Before;

/// <summary>
/// The code smell: the service creates concrete notifiers itself with "new".
/// Every consumer that needs a notifier repeats this switch, and none of them
/// can be unit tested without the real notifier implementations.
/// </summary>
public class OrderNotificationServiceBefore
{
    public string NotifyOrderShipped(Guid orderId, string channel, string recipient)
    {
        var message = $"Your order {orderId.ToString()[..8]} has shipped.";

        if (channel == "email")
            return new EmailNotifier().Send(recipient, message);
        if (channel == "sms")
            return new SmsNotifier().Send(recipient, message);
        if (channel == "push")
            return new PushNotifier().Send(recipient, message);

        throw new NotSupportedException($"Channel '{channel}' is not supported.");
    }
}
