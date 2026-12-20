using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Notifications.DTOs;
using HuyetMach175.Modules.Notifications.Services;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Notifications.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
[Tags("Notifications")]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationsInboxService _inboxService;

    public NotificationsController(INotificationsInboxService inboxService)
    {
        _inboxService = inboxService;
    }

    [HttpGet]
    [EndpointSummary("Lấy danh sách thông báo hộp thư In-App của người dùng hiện tại")]
    [EndpointDescription(
        "Trả về danh sách thông báo phân trang còn hiệu lực (`ExpiresAt == null || ExpiresAt > now`), ưu tiên các cảnh báo khẩn chưa xác nhận (`RequiresAck`) lên đầu.\n\n" +
        "**Hỗ trợ bộ lọc:** `unreadOnly`, `unacknowledgedOnly`, `priority` (`Normal` / `Critical`), `sourceModule` (`Clinical` / `Inventory` / `Donation` / `Notifications`).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về trang thông báo kèm `unreadCount` và `unacknowledgedCriticalCount`.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.")]
    [ProducesResponseType(typeof(NotificationInboxPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetNotificationsAsync(
        [FromQuery] bool unreadOnly = false,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] NotificationPriority? priority = null,
        [FromQuery] string? sourceModule = null,
        [FromQuery] bool unacknowledgedOnly = false,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = User.GetUserId();
        var result = await _inboxService.GetInboxAsync(
            currentUserId,
            unreadOnly,
            pageNumber,
            pageSize,
            priority,
            sourceModule,
            unacknowledgedOnly,
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("unread-count")]
    [EndpointSummary("Đếm số lượng thông báo chưa đọc và cảnh báo khẩn chưa xác nhận")]
    [ProducesResponseType(typeof(UnreadCountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetUnreadCountAsync(CancellationToken cancellationToken = default)
    {
        var currentUserId = User.GetUserId();
        var result = await _inboxService.GetUnreadCountAsync(currentUserId, cancellationToken);
        return Ok(result);
    }

    [HttpPatch("{id:guid}/read")]
    [EndpointSummary("Đánh dấu một thông báo cụ thể là đã đọc")]
    [EndpointDescription(
        "Đánh dấu đã đọc một thông báo thông thường. Nếu thông báo có `requiresAck = true` và chưa xác nhận, API trả `409 Conflict` yêu cầu gọi `POST /api/notifications/{id}/acknowledge`.\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Đánh dấu đã đọc thành công.\n" +
        "- 401 Unauthorized: Chưa đăng nhập.\n" +
        "- 404 NotFound: Không tìm thấy thông báo.\n" +
        "- 409 Conflict: Cảnh báo khẩn bắt buộc xác nhận tiếp nhận trước khi đánh dấu đã đọc.")]
    [ProducesResponseType(typeof(MarkNotificationReadResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> MarkAsReadAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = User.GetUserId();
        var result = await _inboxService.MarkAsReadAsync(currentUserId, id, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/acknowledge")]
    [EndpointSummary("Xác nhận đã tiếp nhận cảnh báo khẩn (Acknowledge)")]
    [EndpointDescription(
        "Ghi nhận thời điểm (`acknowledgedAt`) và người xác nhận (`acknowledgedBy`) cho cảnh báo khẩn bắt buộc xác nhận (`requiresAck = true`), đồng thời đánh dấu thông báo đã đọc.\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Xác nhận tiếp nhận thành công.\n" +
        "- 401 Unauthorized: Chưa đăng nhập.\n" +
        "- 404 NotFound: Không tìm thấy thông báo thuộc người dùng hiện tại.")]
    [ProducesResponseType(typeof(AcknowledgeNotificationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AcknowledgeAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = User.GetUserId();
        var result = await _inboxService.AcknowledgeAsync(currentUserId, id, cancellationToken);
        return Ok(result);
    }

    [HttpPatch("read-all")]
    [EndpointSummary("Đánh dấu tất cả thông báo thường là đã đọc (bỏ qua cảnh báo khẩn chưa Acknowledge)")]
    [EndpointDescription(
        "Đánh dấu đã đọc toàn bộ thông báo thông thường hoặc cảnh báo đã được xác nhận. Các cảnh báo khẩn có `requiresAck = true` và `acknowledgedAt == null` sẽ **không bị đánh dấu đã đọc** để tránh bỏ sót sự cố.\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về số lượng thông báo đã cập nhật.\n" +
        "- 401 Unauthorized: Chưa đăng nhập.")]
    [ProducesResponseType(typeof(MarkAllNotificationsReadResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MarkAllAsReadAsync(CancellationToken cancellationToken = default)
    {
        var currentUserId = User.GetUserId();
        var result = await _inboxService.MarkAllAsReadAsync(currentUserId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("deliveries")]
    [HasPermission("AUDIT_VIEW")]
    [EndpointSummary("Tra cứu hàng đợi gửi email cảnh báo (giám sát lỗi gửi SMTP)")]
    [EndpointDescription(
        "Cho phép Quản trị viên / Ban Giám đốc / Trưởng khoa (quyền `AUDIT_VIEW`) kiểm tra trạng thái các lệnh gửi email trong bảng `notification_deliveries`, đặc biệt lọc các bản ghi `FailedPermanent` hoặc `RetryScheduled`.\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Danh sách lệnh gửi email phân trang.\n" +
        "- 401 Unauthorized: Chưa đăng nhập.\n" +
        "- 403 Forbidden: Không có quyền AUDIT_VIEW.")]
    [ProducesResponseType(typeof(EmailDeliveryPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetEmailDeliveriesAsync(
        [FromQuery] NotificationDeliveryStatus? status = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _inboxService.GetEmailDeliveriesAsync(status, pageNumber, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpPost("deliveries/{deliveryId:guid}/retry")]
    [HasPermission("AUDIT_VIEW")]
    [EndpointSummary("Đưa lệnh gửi email thất bại vào hàng đợi gửi lại ngay")]
    [EndpointDescription(
        "Đặt lại trạng thái lệnh email từ `FailedPermanent` hoặc `RetryScheduled` về `Pending` với `attemptCount = 0` để `NotificationDeliveryWorker` xử lý gửi lại ngay.\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Đã xếp hàng gửi lại thành công.\n" +
        "- 400 BadRequest: Trạng thái lệnh email hiện tại không hỗ trợ thử lại.\n" +
        "- 401 Unauthorized: Chưa đăng nhập.\n" +
        "- 403 Forbidden: Không có quyền AUDIT_VIEW.\n" +
        "- 404 NotFound: Không tìm thấy lệnh gửi email.")]
    [ProducesResponseType(typeof(RetryEmailDeliveryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RetryEmailDeliveryAsync(
        [FromRoute] Guid deliveryId,
        CancellationToken cancellationToken = default)
    {
        var result = await _inboxService.RetryEmailDeliveryAsync(deliveryId, cancellationToken);
        return Ok(result);
    }
}
