namespace MailingSystem.Core.Interfaces;

public interface ICurrentUser
{
    Guid UserId { get; }
}
