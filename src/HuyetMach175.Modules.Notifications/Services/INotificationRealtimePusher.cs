using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Modules.Notifications.DTOs;
using HuyetMach175.Modules.Notifications.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace HuyetMach175.Modules.Notifications.Services;

public interface INotificationRealtimePusher
{
    Task PushAsync(IEnumerable<Notification> notifications, CancellationToken cancellationToken = default);
}

public sealed class SignalRNotificationPusher : INotificationRealtimePusher
{
    private readonly IHubContext<NotificationsHub> _hubContext;
    private readonly ILogger<SignalRNotificationPusher> _logger;

    public SignalRNotificationPusher(
        IHubContext<NotificationsHub> hubContext,
        ILogger<SignalRNotificationPusher> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task PushAsync(IEnumerable<Notification> notifications, CancellationToken cancellationToken = default)
    {
        foreach (var n in notifications)
        {
            try
            {
                var payload = new NotificationRealtimePayload(
                    Id: n.NotificationId,
                    Title: n.Title,
                    Content: n.Content,
                    NotificationType: n.NotificationType,
                    SourceModule: n.SourceModule,
                    ActionPath: n.ActionPath,
                    Priority: n.Priority,
                    RequiresAck: n.RequiresAck,
                    CreatedAt: n.CreatedAt);

                await _hubContext.Clients
                    .Group(NotificationsHub.UserGroup(n.RecipientUserId))
                    .SendAsync(NotificationsHub.ReceiveNotificationMethod, payload, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Không thể đẩy thông báo thời gian thực qua SignalR cho NotificationId={NotificationId}, UserId={UserId}.",
                    n.NotificationId,
                    n.RecipientUserId);
            }
        }
    }
}
