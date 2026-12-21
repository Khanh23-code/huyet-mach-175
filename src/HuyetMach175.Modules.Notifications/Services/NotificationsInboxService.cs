using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Notifications.DTOs;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Notifications.Services;

public interface INotificationsInboxService
{
    Task<NotificationInboxPageDto> GetInboxAsync(
        Guid currentUserId,
        bool unreadOnly,
        int pageNumber,
        int pageSize,
        NotificationPriority? priority = null,
        string? sourceModule = null,
        bool unacknowledgedOnly = false,
        CancellationToken cancellationToken = default);

    Task<UnreadCountResponse> GetUnreadCountAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task<MarkNotificationReadResponse> MarkAsReadAsync(
        Guid currentUserId,
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task<AcknowledgeNotificationResponse> AcknowledgeAsync(
        Guid currentUserId,
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task<MarkAllNotificationsReadResponse> MarkAllAsReadAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task<EmailDeliveryPageDto> GetEmailDeliveriesAsync(
        NotificationDeliveryStatus? status,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<RetryEmailDeliveryResponse> RetryEmailDeliveryAsync(
        Guid deliveryId,
        CancellationToken cancellationToken = default);
}

public sealed class NotificationsInboxService : INotificationsInboxService
{
    private readonly ApplicationDbContext _context;

    public NotificationsInboxService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<NotificationInboxPageDto> GetInboxAsync(
        Guid currentUserId,
        bool unreadOnly,
        int pageNumber,
        int pageSize,
        NotificationPriority? priority = null,
        string? sourceModule = null,
        bool unacknowledgedOnly = false,
        CancellationToken cancellationToken = default)
    {
        var safePageNumber = Math.Max(1, pageNumber);
        var safePageSize = Math.Clamp(pageSize, 1, 50);
        var nowUtc = DateTime.UtcNow;

        var activeQuery = _context.Notifications
            .AsNoTracking()
            .Where(n => n.RecipientUserId == currentUserId &&
                        (n.ExpiresAt == null || n.ExpiresAt > nowUtc));

        var unreadCount = await activeQuery
            .CountAsync(n => !n.IsRead, cancellationToken);

        var unacknowledgedCriticalCount = await activeQuery
            .CountAsync(n => n.RequiresAck && n.AcknowledgedAt == null, cancellationToken);

        var filteredQuery = activeQuery;

        if (unreadOnly)
        {
            filteredQuery = filteredQuery.Where(n => !n.IsRead);
        }

        if (unacknowledgedOnly)
        {
            filteredQuery = filteredQuery.Where(n => n.RequiresAck && n.AcknowledgedAt == null);
        }

        if (priority.HasValue)
        {
            filteredQuery = filteredQuery.Where(n => n.Priority == priority.Value);
        }

        if (!string.IsNullOrWhiteSpace(sourceModule))
        {
            var normalizedModule = sourceModule.Trim();
            filteredQuery = filteredQuery.Where(n => EF.Functions.ILike(n.SourceModule, normalizedModule));
        }

        var totalCount = await filteredQuery.CountAsync(cancellationToken);

        var items = await filteredQuery
            .OrderByDescending(n => n.RequiresAck && n.AcknowledgedAt == null)
            .ThenByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.NotificationId)
            .Skip((safePageNumber - 1) * safePageSize)
            .Take(safePageSize)
            .Select(n => new NotificationItemDto(
                n.NotificationId,
                n.Title,
                n.Content,
                n.NotificationType,
                n.SourceModule,
                n.ResourceType,
                n.ResourceId,
                n.ActionPath,
                n.Priority,
                n.IsRead,
                n.CreatedAt,
                n.ReadAt,
                n.ExpiresAt,
                n.RequiresAck,
                n.AcknowledgedAt,
                n.AcknowledgedBy))
            .ToListAsync(cancellationToken);

        return new NotificationInboxPageDto(
            Items: items,
            TotalCount: totalCount,
            UnreadCount: unreadCount,
            PageNumber: safePageNumber,
            PageSize: safePageSize,
            UnacknowledgedCriticalCount: unacknowledgedCriticalCount);
    }

    public async Task<UnreadCountResponse> GetUnreadCountAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var activeQuery = _context.Notifications
            .AsNoTracking()
            .Where(n => n.RecipientUserId == currentUserId &&
                        (n.ExpiresAt == null || n.ExpiresAt > nowUtc));

        var count = await activeQuery.CountAsync(n => !n.IsRead, cancellationToken);
        var unackedCriticalCount = await activeQuery.CountAsync(
            n => n.RequiresAck && n.AcknowledgedAt == null,
            cancellationToken);

        return new UnreadCountResponse(count, unackedCriticalCount);
    }

    public async Task<MarkNotificationReadResponse> MarkAsReadAsync(
        Guid currentUserId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var notification = await _context.Notifications
            .FirstOrDefaultAsync(
                n => n.NotificationId == notificationId && n.RecipientUserId == currentUserId,
                cancellationToken);

        if (notification is null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy thông báo.");
        }

        if (notification.RequiresAck && notification.AcknowledgedAt is null)
        {
            throw new HttpException(
                StatusCodes.Status409Conflict,
                "Cảnh báo khẩn bắt buộc xác nhận tiếp nhận (Acknowledge) trước khi đánh dấu đã đọc.");
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt ??= DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return new MarkNotificationReadResponse(
            notification.NotificationId,
            notification.IsRead,
            notification.ReadAt);
    }

    public async Task<AcknowledgeNotificationResponse> AcknowledgeAsync(
        Guid currentUserId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var notification = await _context.Notifications
            .FirstOrDefaultAsync(
                n => n.NotificationId == notificationId && n.RecipientUserId == currentUserId,
                cancellationToken);

        if (notification is null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy thông báo.");
        }

        var nowUtc = DateTime.UtcNow;
        var changed = false;

        if (notification.AcknowledgedAt is null)
        {
            notification.AcknowledgedAt = nowUtc;
            notification.AcknowledgedBy = currentUserId;
            changed = true;
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt ??= nowUtc;
            changed = true;
        }

        if (changed)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return new AcknowledgeNotificationResponse(
            notification.NotificationId,
            notification.IsRead,
            notification.ReadAt,
            notification.AcknowledgedAt!.Value,
            notification.AcknowledgedBy ?? currentUserId);
    }

    public async Task<MarkAllNotificationsReadResponse> MarkAllAsReadAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;

        // Tuyệt đối không nuốt cảnh báo khẩn buộc xác nhận (RequiresAck && AcknowledgedAt == null)
        var updatedCount = await _context.Notifications
            .Where(n => n.RecipientUserId == currentUserId &&
                        !n.IsRead &&
                        (!n.RequiresAck || n.AcknowledgedAt != null))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(n => n.IsRead, true)
                    .SetProperty(n => n.ReadAt, nowUtc),
                cancellationToken);

        return new MarkAllNotificationsReadResponse(updatedCount);
    }

    public async Task<EmailDeliveryPageDto> GetEmailDeliveriesAsync(
        NotificationDeliveryStatus? status,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var safePageNumber = Math.Max(1, pageNumber);
        var safePageSize = Math.Clamp(pageSize, 1, 100);

        var query = _context.NotificationDeliveries
            .AsNoTracking()
            .Where(d => d.Channel == NotificationChannel.Email);

        if (status.HasValue)
        {
            query = query.Where(d => d.Status == status.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(d => d.CreatedAt)
            .ThenByDescending(d => d.DeliveryId)
            .Skip((safePageNumber - 1) * safePageSize)
            .Take(safePageSize)
            .Select(d => new EmailDeliveryJobDto(
                d.DeliveryId,
                d.NotificationId,
                d.Destination,
                d.Status,
                d.AttemptCount,
                d.NextAttemptAt,
                d.SentAt,
                d.LastErrorCode,
                d.LastErrorMessage,
                d.CreatedAt))
            .ToListAsync(cancellationToken);

        return new EmailDeliveryPageDto(items, totalCount, safePageNumber, safePageSize);
    }

    public async Task<RetryEmailDeliveryResponse> RetryEmailDeliveryAsync(
        Guid deliveryId,
        CancellationToken cancellationToken = default)
    {
        var delivery = await _context.NotificationDeliveries
            .FirstOrDefaultAsync(d => d.DeliveryId == deliveryId, cancellationToken);

        if (delivery is null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy lệnh gửi email.");
        }

        if (delivery.Status != NotificationDeliveryStatus.FailedPermanent &&
            delivery.Status != NotificationDeliveryStatus.RetryScheduled)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Chỉ có thể thử gửi lại các lệnh email ở trạng thái FailedPermanent hoặc RetryScheduled (hiện tại: {delivery.Status}).");
        }

        var nowUtc = DateTime.UtcNow;
        delivery.Status = NotificationDeliveryStatus.Pending;
        delivery.AttemptCount = 0;
        delivery.NextAttemptAt = nowUtc;
        delivery.LastErrorCode = null;
        delivery.LastErrorMessage = null;

        await _context.SaveChangesAsync(cancellationToken);

        return new RetryEmailDeliveryResponse(delivery.DeliveryId, delivery.Status, delivery.NextAttemptAt);
    }
}
