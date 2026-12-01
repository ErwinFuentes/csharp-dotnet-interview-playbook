using DesignPatterns.Factory;

namespace DesignPatterns.Tests;

public class FactoryTests
{
    [Theory]
    [InlineData(NotificationChannel.Email, typeof(EmailNotifier))]
    [InlineData(NotificationChannel.Sms, typeof(SmsNotifier))]
    [InlineData(NotificationChannel.Push, typeof(PushNotifier))]
    public void Create_returns_the_notifier_for_each_channel(NotificationChannel channel, Type expectedType)
    {
        var notifier = new NotifierFactory().Create(channel);

        Assert.IsType(expectedType, notifier);
        Assert.Equal(channel, notifier.Channel);
    }

    [Fact]
    public void Create_throws_for_undefined_channel()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NotifierFactory().Create((NotificationChannel)99));
    }

    [Fact]
    public void Consumer_can_be_tested_with_a_fake_factory()
    {
        var service = new OrderNotificationService(new FakeFactory());

        var result = service.NotifyOrderShipped(Guid.NewGuid(), NotificationChannel.Email, "ana@example.com");

        Assert.StartsWith("[Fake]", result);
    }

    [Fact]
    public void Sms_notifier_truncates_long_messages()
    {
        var result = new SmsNotifier().Send("+1-555-0100", new string('x', 500));

        Assert.EndsWith("...", result);
        Assert.Equal(SmsNotifier.MaxLength, result.Length - "[SMS] to +1-555-0100: ".Length);
    }

    [Fact]
    public void Factory_method_subclasses_decide_the_product()
    {
        var id = Guid.NewGuid();

        Assert.StartsWith("[Email]", new EmailConfirmationSender().SendConfirmation(id, "ana@example.com"));
        Assert.StartsWith("[SMS]", new SmsConfirmationSender().SendConfirmation(id, "+1-555-0100"));
    }

    private class FakeFactory : INotifierFactory
    {
        public INotifier Create(NotificationChannel channel) => new FakeNotifier(channel);
    }

    private class FakeNotifier(NotificationChannel channel) : INotifier
    {
        public NotificationChannel Channel => channel;

        public string Send(string recipient, string message) => $"[Fake] {recipient}: {message}";
    }
}
