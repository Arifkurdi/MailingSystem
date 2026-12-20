using MailingSystem.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace MailingSystem.Hubs;

[Authorize]
public class NotificationHub(ICurrentUser currentUser, INotificationService notifications) : Hub
{
    internal static string GroupFor(Guid userId) => $"notifications:{userId:D}";

    public override async Task OnConnectedAsync()
    {
        try
        {
            await notifications.GetUnreadCountAsync(currentUser.UserId);
        }
        catch (UnauthorizedAccessException)
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(currentUser.UserId), Context.ConnectionAborted);
        await base.OnConnectedAsync();
    }
}

internal sealed class SignalRNotificationPublisher(IHubContext<NotificationHub> hub) : INotificationPublisher
{
    public Task NotifyChangedAsync(IEnumerable<Guid> userIds) =>
        hub.Clients.Groups(userIds.Select(NotificationHub.GroupFor).ToArray()).SendAsync("NotificationsChanged");
}
