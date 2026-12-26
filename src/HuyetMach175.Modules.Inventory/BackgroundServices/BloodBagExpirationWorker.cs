using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HuyetMach175.Modules.Inventory.BackgroundServices;

public class BloodBagExpirationWorker : BackgroundService
{
    private const int DefaultIntervalMinutes = 30;
    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<BloodBagExpirationWorker> _logger;

    public BloodBagExpirationWorker(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<BloodBagExpirationWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalMinutes = _configuration.GetValue<int?>("BloodBagExpiration:IntervalMinutes") ?? DefaultIntervalMinutes;
        if (intervalMinutes < 1)
        {
            intervalMinutes = DefaultIntervalMinutes;
        }

        _logger.LogInformation("BloodBagExpirationWorker is starting with interval {IntervalMinutes} minute(s).", intervalMinutes);

        await CheckAndLockExpiredBagsAsync();

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));

        while (!stoppingToken.IsCancellationRequested)
        {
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

            await CheckAndLockExpiredBagsAsync();
        }

        _logger.LogInformation("BloodBagExpirationWorker is stopping.");
    }

    public async Task<int> CheckAndLockExpiredBagsAsync()
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var notificationService = scope.ServiceProvider.GetService<INotificationIngestionService>();

            var now = DateTime.UtcNow;
            var nowVn = VietnamClock.ConvertUtcToVietnam(now);
            var nowVnText = nowVn.ToString("dd/MM/yyyy HH:mm");

            // Whitelist tường minh — tuyệt đối loại trừ ISSUED, TRANSFUSED, DISCARDED, PROCESSED.
            var expiredBags = await context.BloodBags
                .Include(b => b.Location)
                .Where(b => b.ExpiredAt <= now &&
                            (b.Status == BagStatus.NEWLY_COLLECTED ||
                             b.Status == BagStatus.READY_TESTING ||
                             b.Status == BagStatus.TESTED_PASSED ||
                             b.Status == BagStatus.AVAILABLE ||
                             b.Status == BagStatus.RESERVED ||
                             (b.Status == BagStatus.LOCKED && string.IsNullOrEmpty(b.DiscardReason))))
                .ToListAsync();

            if (expiredBags.Count == 0)
            {
                return 0;
            }

            _logger.LogInformation("Found {Count} expired blood bag(s) to automatically lock.", expiredBags.Count);

            var bagsRequiringRelocation = new List<BloodBag>();
            var expiredReservedBagIds = new List<Guid>();
            var affectedRequestAlerts = new List<ExpiredReservedRequestAlert>();

            await using var transaction = await context.Database.BeginTransactionAsync();

            foreach (var bag in expiredBags)
            {
                var oldStatus = bag.Status;
                var currentZone = bag.Location?.Zone;
                var requiresZoneRelocation = bag.Location != null &&
                    !BloodComponentStorageRules.IsZoneCompatibleWithStatus(bag.Location.Zone, BagStatus.LOCKED);

                if (requiresZoneRelocation)
                {
                    bagsRequiringRelocation.Add(bag);
                }

                if (oldStatus == BagStatus.RESERVED)
                {
                    expiredReservedBagIds.Add(bag.BagId);
                }

                bag.Status = BagStatus.LOCKED;
                if (string.IsNullOrWhiteSpace(bag.DiscardReason))
                {
                    bag.DiscardReason = "EXPIRED";
                }

                var locationLabel = bag.Location != null
                    ? $"{bag.Location.RefrigeratorName} - {bag.Location.ShelfNumber} ({bag.Location.Zone})"
                    : "Chưa phân bổ vị trí";

                var expiredAtVn = VietnamClock.ConvertUtcToVietnam(bag.ExpiredAt);

                var changeReason = requiresZoneRelocation
                    ? $"Hệ thống tự động khóa do hết hạn ({expiredAtVn:dd/MM/yyyy HH:mm} VN). Cảnh báo lệch phân vùng tại '{locationLabel}', cần chuyển sang tủ chờ hủy (DISPOSAL_HOLD)."
                    : $"Hệ thống tự động tạm khóa do hết hạn sử dụng ({expiredAtVn:dd/MM/yyyy HH:mm} VN) tại lần quét {nowVnText} VN.";

                var statusNote = requiresZoneRelocation
                    ? $"Tự động khóa do hết hạn lúc {nowVnText} VN. Cảnh báo: cần chuyển vật lý từ {currentZone} sang tủ chờ hủy (DISPOSAL_HOLD)."
                    : $"Hệ thống tự động tạm khóa do hết hạn sử dụng lúc {nowVnText} VN.";

                var auditLog = new AuditLog
                {
                    TableName = "blood_bags",
                    RecordId = bag.BagId,
                    ActionType = ActionType.STATUS_CHANGE,
                    OldState = JsonSerializer.Serialize(new
                    {
                        status = oldStatus.ToString(),
                        expiredAt = bag.ExpiredAt,
                        locationId = bag.LocationId,
                        locationZone = currentZone?.ToString()
                    }),
                    NewState = JsonSerializer.Serialize(new
                    {
                        status = BagStatus.LOCKED.ToString(),
                        discardReason = bag.DiscardReason,
                        locationId = bag.LocationId,
                        locationZone = currentZone?.ToString(),
                        requiresZoneRelocation
                    }),
                    PerformedBy = null,
                    IpAddress = "127.0.0.1 (System Worker)",
                    ChangeReason = Truncate255(changeReason),
                    CreatedAt = now
                };
                context.AuditLogs.Add(auditLog);

                if (oldStatus != BagStatus.LOCKED)
                {
                    context.BloodBagStatusLogs.Add(new BloodBagStatusLog
                    {
                        BagId = bag.BagId,
                        FromStatus = oldStatus,
                        ToStatus = BagStatus.LOCKED,
                        PerformedById = null,
                        AuditLogId = auditLog.LogId,
                        Notes = Truncate255(statusNote),
                        CreatedAt = now
                    });
                }
            }

            if (expiredReservedBagIds.Count > 0)
            {
                affectedRequestAlerts = await ReleaseExpiredReservedAllocationsAsync(
                    context,
                    expiredReservedBagIds,
                    now,
                    nowVnText);
            }

            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation(
                "Successfully locked {Count} expired blood bag(s) ({RelocationCount} requiring physical zone relocation, {ReservedCount} released from RESERVED).",
                expiredBags.Count,
                bagsRequiringRelocation.Count,
                expiredReservedBagIds.Count);

            if (notificationService != null)
            {
                if (bagsRequiringRelocation.Count > 0)
                {
                    await NotifyZoneRelocationRequiredAsync(notificationService, bagsRequiringRelocation, now);
                }

                if (affectedRequestAlerts.Count > 0)
                {
                    await NotifyExpiredReservedRequestsAsync(notificationService, affectedRequestAlerts, now);
                }
            }

            return expiredBags.Count;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Concurrency conflict detected while locking expired blood bags; will retry on next pass.");
            return 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while checking and locking expired blood bags.");
            return 0;
        }
    }

    private static async Task<List<ExpiredReservedRequestAlert>> ReleaseExpiredReservedAllocationsAsync(
        ApplicationDbContext context,
        List<Guid> expiredReservedBagIds,
        DateTime nowUtc,
        string nowVnText)
    {
        var allocations = await context.BloodAllocations
            .Include(a => a.Bag)
            .Include(a => a.Request)
                .ThenInclude(r => r!.Items)
                    .ThenInclude(i => i.ComponentType)
            .Where(a => a.Status == AllocationStatus.RESERVED && expiredReservedBagIds.Contains(a.BagId))
            .ToListAsync();

        var openSessions = await context.BloodHandoverSessions
            .Include(s => s.Items)
            .Where(s =>
                (s.Status == HandoverSessionStatus.PREPARING || s.Status == HandoverSessionStatus.DISPATCHED) &&
                s.Items.Any(i => expiredReservedBagIds.Contains(i.BagId)))
            .ToListAsync();

        var expiredSessionCodesByRequestId = new Dictionary<Guid, List<string>>();
        foreach (var session in openSessions)
        {
            var oldSessionStatus = session.Status;
            session.Status = HandoverSessionStatus.EXPIRED;

            if (!expiredSessionCodesByRequestId.TryGetValue(session.RequestId, out var codes))
            {
                codes = new List<string>();
                expiredSessionCodesByRequestId[session.RequestId] = codes;
            }
            codes.Add(session.SessionCode);

            context.AuditLogs.Add(new AuditLog
            {
                TableName = "blood_handover_sessions",
                RecordId = session.HandoverSessionId,
                ActionType = ActionType.STATUS_CHANGE,
                OldState = JsonSerializer.Serialize(new { status = oldSessionStatus.ToString() }),
                NewState = JsonSerializer.Serialize(new
                {
                    status = HandoverSessionStatus.EXPIRED.ToString(),
                    reason = "RESERVED_BAG_EXPIRED",
                    expiredBagIds = session.Items
                        .Where(i => expiredReservedBagIds.Contains(i.BagId))
                        .Select(i => i.BagId)
                        .ToList()
                }),
                PerformedBy = null,
                IpAddress = "127.0.0.1 (System Worker)",
                ChangeReason = Truncate255($"Tự động đóng phiên bàn giao {session.SessionCode} lúc {nowVnText} VN do có túi máu trong lô đã hết hạn sử dụng."),
                CreatedAt = nowUtc
            });
        }

        var alerts = new List<ExpiredReservedRequestAlert>();

        foreach (var requestGroup in allocations.Where(a => a.Request != null).GroupBy(a => a.RequestId))
        {
            var bloodRequest = requestGroup.First().Request!;
            var oldRequestStatus = bloodRequest.Status;
            var expiredBarcodes = new List<string>();
            var releasedVolumeMl = 0;

            foreach (var allocation in requestGroup)
            {
                allocation.Status = AllocationStatus.CANCELLED;

                if (allocation.Bag != null)
                {
                    expiredBarcodes.Add(allocation.Bag.Barcode);
                    releasedVolumeMl += allocation.Bag.VolumeMl;
                    var matchingItem = bloodRequest.Items
                        .FirstOrDefault(i => i.ComponentTypeId == allocation.Bag.ComponentTypeId &&
                                             (i.AllocatedVolumeMl > 0 || i.AllocatedUnits > 0));
                    if (matchingItem != null)
                    {
                        matchingItem.AllocatedUnits = Math.Max(0, matchingItem.AllocatedUnits - 1);
                        matchingItem.AllocatedVolumeMl = Math.Max(0, matchingItem.AllocatedVolumeMl - allocation.Bag.VolumeMl);
                        if (!BloodVolumeAllocationPolicy.IsItemFulfilled(matchingItem, matchingItem.ComponentType?.TypeCode))
                        {
                            matchingItem.IsFulfilledWithinTolerance = false;
                        }
                    }
                }
            }

            var revertedToPending = false;
            if (bloodRequest.Status == RequestStatus.READY &&
                bloodRequest.Items.Any(i => !BloodVolumeAllocationPolicy.IsItemFulfilled(i, i.ComponentType?.TypeCode)))
            {
                bloodRequest.Status = RequestStatus.PENDING;
                revertedToPending = true;
            }

            context.AuditLogs.Add(new AuditLog
            {
                TableName = "blood_requests",
                RecordId = bloodRequest.RequestId,
                ActionType = ActionType.STATUS_CHANGE,
                OldState = JsonSerializer.Serialize(new { status = oldRequestStatus.ToString() }),
                NewState = JsonSerializer.Serialize(new
                {
                    status = bloodRequest.Status.ToString(),
                    cancelledAllocationIds = requestGroup.Select(a => a.AllocationId).ToList(),
                    expiredBarcodes,
                    releasedVolumeMl,
                    revertedToPending
                }),
                PerformedBy = null,
                IpAddress = "127.0.0.1 (System Worker)",
                ChangeReason = Truncate255(
                    $"Tự động hủy giữ chỗ {expiredBarcodes.Count} túi hết hạn ({releasedVolumeMl} ml: {string.Join(", ", expiredBarcodes)}) trên phiếu {bloodRequest.RequestCode}" +
                    (revertedToPending ? " và lùi trạng thái phiếu từ READY về PENDING." : ".")),
                CreatedAt = nowUtc
            });

            expiredSessionCodesByRequestId.TryGetValue(bloodRequest.RequestId, out var closedSessions);
            alerts.Add(new ExpiredReservedRequestAlert(
                bloodRequest.RequestId,
                bloodRequest.RequestCode,
                bloodRequest.DoctorId,
                expiredBarcodes,
                revertedToPending,
                closedSessions ?? new List<string>()));
        }

        return alerts;
    }

    private async Task NotifyExpiredReservedRequestsAsync(
        INotificationIngestionService notificationService,
        List<ExpiredReservedRequestAlert> alerts,
        DateTime nowUtc)
    {
        try
        {
            var localDate = VietnamClock.ConvertUtcToVietnam(nowUtc).ToString("yyyy-MM-dd");

            foreach (var alert in alerts)
            {
                var bagList = string.Join(", ", alert.ExpiredBarcodes);
                var statusNote = alert.RevertedToPending
                    ? " Phiếu đã tự động lùi từ READY về PENDING để chọn túi thay thế."
                    : string.Empty;
                var sessionNote = alert.ClosedSessionCodes.Count > 0
                    ? $" Các phiên bàn giao đang mở ({string.Join(", ", alert.ClosedSessionCodes)}) đã tự động đóng."
                    : string.Empty;

                var content = $"Túi máu đang giữ chỗ ({bagList}) cho phiếu {alert.RequestCode} đã quá hạn sử dụng và bị hệ thống tự động hủy giữ chỗ.{statusNote}{sessionNote} Vui lòng kiểm tra và điều phối túi máu thay thế ngay.";

                await notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: $"Khẩn: Túi máu giữ chỗ cho phiếu {alert.RequestCode} đã hết hạn",
                    Content: content,
                    NotificationType: "RESERVED_BAG_EXPIRED",
                    SourceModule: "Inventory",
                    UserIds: alert.DoctorId.HasValue ? new[] { alert.DoctorId.Value } : null,
                    PermissionCode: "BLOOD_REQUEST_APPROVE",
                    SourceEventId: alert.RequestId,
                    DeduplicationKeyPrefix: $"reserved-bag-expired:{alert.RequestId}:{localDate}",
                    ResourceType: "blood_request",
                    ResourceId: alert.RequestId,
                    ActionPath: "/coordination/queue",
                    Priority: NotificationPriority.Critical,
                    EnqueueEmail: true,
                    EmailCategoryLabel: "Cảnh báo túi giữ chỗ hết hạn",
                    EmailCtaLabel: "Mở hàng đợi điều phối",
                    RequiresAck: true));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send notifications for expired reserved blood bags.");
        }
    }

    private async Task NotifyZoneRelocationRequiredAsync(
        INotificationIngestionService notificationService,
        List<BloodBag> bagsRequiringRelocation,
        DateTime nowUtc)
    {
        try
        {
            var localDate = VietnamClock.ConvertUtcToVietnam(nowUtc).ToString("yyyy-MM-dd");
            foreach (var bag in bagsRequiringRelocation)
            {
                var locationName = bag.Location != null
                    ? $"{bag.Location.RefrigeratorName} - {bag.Location.ShelfNumber}"
                    : "Chưa xác định";
                var currentZone = bag.Location?.Zone.ToString() ?? "N/A";

                await notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: $"Cần chuyển tủ chờ hủy: túi máu hết hạn {bag.Barcode}",
                    Content: $"Túi máu {bag.Barcode} đã tự động chuyển sang trạng thái LOCKED do hết hạn sử dụng, nhưng hiện vẫn nằm tại '{locationName}' (phân khu {currentZone}). Vui lòng điều chuyển vật lý sang tủ cách ly chờ hủy (DISPOSAL_HOLD).",
                    NotificationType: "INVENTORY_ZONE_RELOCATION_REQUIRED",
                    SourceModule: "Inventory",
                    PermissionCode: "INVENTORY_EDIT",
                    SourceEventId: bag.BagId,
                    DeduplicationKeyPrefix: $"bag-expired-relocation:{bag.BagId}:{localDate}",
                    ResourceType: "blood_bag",
                    ResourceId: bag.BagId,
                    ActionPath: "/inventory/stock",
                    Priority: NotificationPriority.Critical,
                    EnqueueEmail: true,
                    EmailCategoryLabel: "Cảnh báo túi hết hạn cần chuyển tủ",
                    EmailCtaLabel: "Mở tồn kho túi máu",
                    RequiresAck: false));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send zone relocation notifications for expired blood bags.");
        }
    }

    private sealed record ExpiredReservedRequestAlert(
        Guid RequestId,
        string RequestCode,
        Guid? DoctorId,
        List<string> ExpiredBarcodes,
        bool RevertedToPending,
        List<string> ClosedSessionCodes);

    private static string Truncate255(string value) =>
        AuditLogHelper.TruncateSafe(value) ?? string.Empty;
}