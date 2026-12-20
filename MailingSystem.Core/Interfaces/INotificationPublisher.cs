namespace MailingSystem.Core.Interfaces;

public interface INotificationPublisher
{
    Task NotifyChangedAsync(IEnumerable<Guid> userIds);
}
