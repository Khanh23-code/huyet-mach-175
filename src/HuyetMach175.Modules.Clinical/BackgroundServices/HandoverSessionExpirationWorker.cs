using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.SharedKernel.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HuyetMach175.Modules.Clinical.BackgroundServices;

public class HandoverSessionExpirationWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<HandoverSessionExpirationWorker> _logger;

    public HandoverSessionExpirationWorker(IServiceProvider serviceProvider, ILogger<HandoverSessionExpirationWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("HandoverSessionExpirationWorker is starting.");

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunExpirationPassAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while expiring overdue blood handover sessions.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("HandoverSessionExpirationWorker is stopping.");
    }

    private async Task RunExpirationPassAsync(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var notificationService = scope.ServiceProvider.GetService<INotificationIngestionService>();
        var expiredCount = await ExpireOverdueSessionsAsync(
            context,
            DateTime.UtcNow,
            stoppingToken,
            notificationService,
            _logger);

        if (expiredCount > 0)
        {
            _logger.LogInformation("Automatically expired {Count} overdue blood handover session(s).", expiredCount);
        }
    }

    public static async Task<int> ExpireOverdueSessionsAsync(
        ApplicationDbContext context,
        DateTime nowUtc,
        CancellationToken cancellationToken = default,
        INotificationIngestionService? notificationService = null,
        ILogger? logger = null)
    {
        var overdueSessions = await context.BloodHandoverSessions
            .Include(s => s.Items)
                .ThenInclude(i => i.Bag)
            .Include(s => s.Request)
                .ThenInclude(r => r!.Doctor)
            .Where(s =>
                (s.Status == HandoverSessionStatus.PREPARING || s.Status == HandoverSessionStatus.DISPATCHED) &&
                s.ExpiresAt <= nowUtc)
            .ToListAsync(cancellationToken);

        if (overdueSessions.Count == 0)
        {
            return 0;
        }

        var expiredSummaries = new List<(Guid SessionId, string SessionCode, HandoverSessionStatus OldStatus, Guid RequestId, string RequestCode, string PatientName, Guid? DoctorId, Guid? DepartmentId, int BagCount)>();

        foreach (var session in overdueSessions)
        {
            var oldStatus = session.Status;
            session.Status = HandoverSessionStatus.EXPIRED;

            expiredSummaries.Add((
                session.HandoverSessionId,
                session.SessionCode,
                oldStatus,
                session.RequestId,
                session.Request?.RequestCode ?? string.Empty,
                session.Request?.PatientName ?? string.Empty,
                session.Request?.DoctorId,
                session.Request?.Doctor?.DepartmentId,
                session.Items.Count));

            context.AuditLogs.Add(new AuditLog
            {
                TableName = "blood_handover_sessions",
                RecordId = session.HandoverSessionId,
                ActionType = ActionType.STATUS_CHANGE,
                OldState = JsonSerializer.Serialize(new
                {
                    status = oldStatus.ToString()
                }),
                NewState = JsonSerializer.Serialize(new
                {
                    status = HandoverSessionStatus.EXPIRED.ToString(),
                    expiredAt = nowUtc,
                    bagIds = session.Items.Select(i => i.BagId).ToList(),
                    barcodes = session.Items.Where(i => i.Bag != null).Select(i => i.Bag!.Barcode).ToList()
                }),
                PerformedBy = null,
                ChangeReason = $"Phiên bàn giao {session.SessionCode} ({oldStatus}) tự động hết hạn (timeout); giữ nguyên trạng thái RESERVED và vị trí tủ cho các túi máu.",
                CreatedAt = nowUtc
            });
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Phiên vừa được xác nhận hoặc hủy đồng thời bởi request khác (xmin conflict) — bỏ qua an toàn.
            context.ChangeTracker.Clear();
            return 0;
        }

        if (notificationService != null)
        {
            foreach (var item in expiredSummaries)
            {
                try
                {
                    var title = $"Phiên bàn giao {item.SessionCode} đã quá hạn chờ xác nhận";
                    var content = $"Lô bàn giao {item.SessionCode} ({item.BagCount} túi máu cho phiếu {item.RequestCode} - BN {item.PatientName}) đã tự động đóng do quá thời gian chờ. Các túi máu vẫn được giữ chỗ (RESERVED) tại kho, vui lòng mở lại lô xuất mới khi sẵn sàng tiếp nhận.";

                    // 1. Báo cho khoa Lâm sàng (Bác sĩ + toàn bộ Điều dưỡng cùng khoa)
                    if (item.DepartmentId.HasValue || item.DoctorId.HasValue)
                    {
                        await notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                            Title: title,
                            Content: content,
                            NotificationType: "HANDOVER_SESSION_EXPIRED",
                            SourceModule: "Clinical",
                            UserIds: item.DoctorId.HasValue ? new[] { item.DoctorId.Value } : null,
                            PermissionCode: "BLOOD_HANDOVER_EDIT",
                            DepartmentId: item.DepartmentId,
                            SourceEventId: item.SessionId,
                            DeduplicationKeyPrefix: $"handover-expired:clin:{item.SessionId}",
                            ResourceType: "HANDOVER_SESSION",
                            ResourceId: item.SessionId,
                            ActionPath: "/clinical/handovers",
                            Priority: NotificationPriority.Normal,
                            RequiresAck: false), cancellationToken);
                    }

                    // 2. Báo cho KTV Kho & Điều phối Ngân hàng máu
                    await notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                        Title: title,
                        Content: content,
                        NotificationType: "HANDOVER_SESSION_EXPIRED",
                        SourceModule: "Clinical",
                        PermissionCode: "BLOOD_REQUEST_APPROVE",
                        SourceEventId: item.SessionId,
                        DeduplicationKeyPrefix: $"handover-expired:bbnk:{item.SessionId}",
                        ResourceType: "HANDOVER_SESSION",
                        ResourceId: item.SessionId,
                        ActionPath: "/coordination/handover",
                        Priority: NotificationPriority.Normal,
                        RequiresAck: false), cancellationToken);
                }
                catch (Exception ex)
                {
                    logger?.LogWarning(ex, "Không thể gửi thông báo hết hạn phiên bàn giao {SessionCode}.", item.SessionCode);
                }
            }
        }

        return overdueSessions.Count;
    }
}
