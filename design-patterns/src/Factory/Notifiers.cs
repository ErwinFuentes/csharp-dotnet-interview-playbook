namespace DesignPatterns.Factory;

public enum NotificationChannel
{
    Email,
    Sms,
    Push
}

/// <summary>The product: what every notifier can do.</summary>
public interface INotifier
{
    NotificationChannel Channel { get; }

    /// <summary>Sends the message and returns a description of what was sent (for the demo and tests).</summary>
    string Send(string recipient, string message);
}

public class EmailNotifier : INotifier
{
    public NotificationChannel Channel => NotificationChannel.Email;

    public string Send(string recipient, string message)
    {
        if (!recipient.Contains('@'))
            throw new ArgumentException($"'{recipient}' is not a valid email address.", nameof(recipient));

        return $"[Email] to {recipient}: {message}";
    }
}

public class SmsNotifier : INotifier
{
    public const int MaxLength = 160;

    public NotificationChannel Channel => NotificationChannel.Sms;

    public string Send(string recipient, string message)
    {
        var text = message.Length > MaxLength ? message[..(MaxLength - 3)] + "..." : message;
        return $"[SMS] to {recipient}: {text}";
    }
}

public class PushNotifier : INotifier
{
    public NotificationChannel Channel => NotificationChannel.Push;

    public string Send(string recipient, string message) => $"[Push] to device {recipient}: {message}";
}
