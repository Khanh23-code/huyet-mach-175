using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.SharedKernel.Common;

namespace HuyetMach175.Modules.Audit.Services;

/// <summary>
/// Dịch vụ ghi nhật ký kiểm toán append-only dùng chung.
/// </summary>
public interface IAuditWriter
{
    AuditLog AddAuditLog(
        string tableName,
        Guid recordId,
        ActionType actionType,
        object? oldState,
        object newState,
        string? changeReason,
        Guid? performedBy = null,
        string? ipAddress = null,
        DateTime? createdAtUtc = null,
        string? correlationId = null);

    BloodBagStatusLog AddBagStatusLog(
        Guid bagId,
        BagStatus fromStatus,
        BagStatus toStatus,
        Guid? auditLogId,
        string? notes,
        Guid? performedById = null,
        DateTime? createdAtUtc = null,
        string? reasonCode = null,
        decimal? temperature = null);
}

public class AuditWriter : IAuditWriter
{
    private readonly ApplicationDbContext _context;
    private readonly IAuditContextAccessor _auditContext;

    public AuditWriter(ApplicationDbContext context, IAuditContextAccessor auditContext)
    {
        _context = context;
        _auditContext = auditContext;
    }

    public AuditLog AddAuditLog(
        string tableName,
        Guid recordId,
        ActionType actionType,
        object? oldState,
        object newState,
        string? changeReason,
        Guid? performedBy = null,
        string? ipAddress = null,
        DateTime? createdAtUtc = null,
        string? correlationId = null)
    {
        var log = AuditLogHelper.CreateAuditLog(
            tableName,
            recordId,
            actionType,
            oldState,
            newState,
            performedBy ?? _auditContext.GetCurrentUserId(),
            changeReason,
            ipAddress ?? _auditContext.GetClientIpAddress(),
            createdAtUtc,
            correlationId ?? _auditContext.GetCorrelationId());

        _context.AuditLogs.Add(log);
        return log;
    }

    public BloodBagStatusLog AddBagStatusLog(
        Guid bagId,
        BagStatus fromStatus,
        BagStatus toStatus,
        Guid? auditLogId,
        string? notes,
        Guid? performedById = null,
        DateTime? createdAtUtc = null,
        string? reasonCode = null,
        decimal? temperature = null)
    {
        var log = AuditLogHelper.CreateBagStatusLog(
            bagId,
            fromStatus,
            toStatus,
            performedById ?? _auditContext.GetCurrentUserId(),
            auditLogId,
            notes,
            createdAtUtc,
            reasonCode,
            temperature);

        _context.BloodBagStatusLogs.Add(log);
        return log;
    }
}
