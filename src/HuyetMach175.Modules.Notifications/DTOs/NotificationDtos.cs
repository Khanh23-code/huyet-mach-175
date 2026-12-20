using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Notifications.DTOs;

public sealed record NotificationItemDto(
    Guid Id,
    string Title,
    string Content,
    string NotificationType,
    string SourceModule,
    string? ResourceType,
    Guid? ResourceId,
    string? ActionPath,
    NotificationPriority Priority,
    bool IsRead,
    DateTime CreatedAt,
    DateTime? ReadAt,
    DateTime? ExpiresAt,
    bool RequiresAck = false,
    DateTime? AcknowledgedAt = null,
    Guid? AcknowledgedBy = null);

public sealed record NotificationInboxPageDto(
    IReadOnlyList<NotificationItemDto> Items,
    int TotalCount,
    int UnreadCount,
    int PageNumber,
    int PageSize,
    int UnacknowledgedCriticalCount = 0);

public sealed record UnreadCountResponse(
    int Count,
    int UnacknowledgedCriticalCount = 0);

public sealed record MarkNotificationReadResponse(
    Guid Id,
    bool IsRead,
    DateTime? ReadAt);

public sealed record AcknowledgeNotificationResponse(
    Guid Id,
    bool IsRead,
    DateTime? ReadAt,
    DateTime AcknowledgedAt,
    Guid AcknowledgedBy);

public sealed record MarkAllNotificationsReadResponse(int UpdatedCount);

public sealed record NotificationRealtimePayload(
    Guid Id,
    string Title,
    string Content,
    string NotificationType,
    string SourceModule,
    string? ActionPath,
    NotificationPriority Priority,
    bool RequiresAck,
    DateTime CreatedAt);

public sealed record EmailDeliveryJobDto(
    Guid DeliveryId,
    Guid? NotificationId,
    string Destination,
    NotificationDeliveryStatus Status,
    int AttemptCount,
    DateTime NextAttemptAt,
    DateTime? SentAt,
    string? LastErrorCode,
    string? LastErrorMessage,
    DateTime CreatedAt);

public sealed record EmailDeliveryPageDto(
    IReadOnlyList<EmailDeliveryJobDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

public sealed record RetryEmailDeliveryResponse(
    Guid DeliveryId,
    NotificationDeliveryStatus Status,
    DateTime NextAttemptAt);
