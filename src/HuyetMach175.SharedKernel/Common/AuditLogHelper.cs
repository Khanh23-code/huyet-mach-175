using System.Security.Claims;
using System.Text.Json;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using Microsoft.AspNetCore.Http;

namespace HuyetMach175.SharedKernel.Common;

public interface IAuditContextAccessor
{
    Guid? GetCurrentUserId();
    string? GetClientIpAddress();
}

public sealed class HttpAuditContextAccessor : IAuditContextAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpAuditContextAccessor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? GetCurrentUserId()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user == null)
        {
            return null;
        }

        var rawId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? user.FindFirst("sub")?.Value;
        return Guid.TryParse(rawId, out var userId) ? userId : null;
    }

    public string? GetClientIpAddress()
    {
        var context = _httpContextAccessor.HttpContext;
        if (context == null)
        {
            return null;
        }

        var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwardedFor))
        {
            var firstIp = forwardedFor.Split(',')[0].Trim();
            if (!string.IsNullOrWhiteSpace(firstIp))
            {
                return AuditLogHelper.TruncateSafe(firstIp, 45);
            }
        }

        var remoteIp = context.Connection.RemoteIpAddress?.ToString();
        return string.IsNullOrWhiteSpace(remoteIp) ? null : AuditLogHelper.TruncateSafe(remoteIp, 45);
    }
}

public static class AuditLogHelper
{
    public const int MaxNoteLength = 255;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>
    /// Cắt chuỗi an toàn ở ranh giới từ (nếu có) và thêm "..." để không vượt quá giới hạn DB
    /// mà vẫn tránh cắt ngang giữa từ/mã túi.
    /// </summary>
    public static string? TruncateSafe(string? value, int maxLength = MaxNoteLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var trimmed = value.Trim();
        if (trimmed.Length <= maxLength)
        {
            return trimmed;
        }

        if (maxLength <= 3)
        {
            return trimmed[..maxLength];
        }

        var limit = maxLength - 3;
        var lastSpace = trimmed.LastIndexOf(' ', limit);
        var cutAt = lastSpace >= limit / 2 ? lastSpace : limit;
        return $"{trimmed[..cutAt].TrimEnd()}...";
    }

    public static AuditLog CreateAuditLog(
        string tableName,
        Guid recordId,
        ActionType actionType,
        object? oldState,
        object newState,
        Guid? performedBy,
        string? changeReason,
        string? ipAddress = null,
        DateTime? createdAtUtc = null)
    {
        return new AuditLog
        {
            LogId = Guid.CreateVersion7(),
            TableName = TruncateSafe(tableName, 50) ?? tableName,
            RecordId = recordId,
            ActionType = actionType,
            OldState = oldState == null ? null : JsonSerializer.Serialize(oldState, SerializerOptions),
            NewState = JsonSerializer.Serialize(newState, SerializerOptions),
            PerformedBy = performedBy,
            IpAddress = TruncateSafe(ipAddress, 45),
            ChangeReason = TruncateSafe(changeReason, MaxNoteLength),
            CreatedAt = createdAtUtc ?? DateTime.UtcNow
        };
    }

    public static BloodBagStatusLog CreateBagStatusLog(
        Guid bagId,
        BagStatus fromStatus,
        BagStatus toStatus,
        Guid? performedById,
        Guid? auditLogId,
        string? notes,
        DateTime? createdAtUtc = null)
    {
        return new BloodBagStatusLog
        {
            LogId = Guid.CreateVersion7(),
            BagId = bagId,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            PerformedById = performedById,
            AuditLogId = auditLogId,
            Notes = TruncateSafe(notes, MaxNoteLength),
            CreatedAt = createdAtUtc ?? DateTime.UtcNow
        };
    }
}
