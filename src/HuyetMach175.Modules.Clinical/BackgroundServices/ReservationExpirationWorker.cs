using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HuyetMach175.Modules.Clinical.BackgroundServices;

public class ReservationExpirationWorker : BackgroundService
{
    public const int DefaultReservationHours = 48;
    public const int PreExpiryWarningHours = 4;
    private static readonly TimeSpan PollingInterval = TimeSpan.FromMinutes(1);

    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ReservationExpirationWorker> _logger;

    public ReservationExpirationWorker(
        IServiceProvider serviceProvider,
        ILogger<ReservationExpirationWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public static DateTime GetEffectiveExpiresAt(BloodAllocation allocation)
        => allocation.ReservationExpiresAt ?? allocation.ReservedAt.AddHours(DefaultReservationHours);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ReservationExpirationWorker is starting.");

        using var timer = new PeriodicTimer(PollingInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunPassAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while processing blood reservation expirations.");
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

        _logger.LogInformation("ReservationExpirationWorker is stopping.");
    }

    private async Task RunPassAsync(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var notificationService = scope.ServiceProvider.GetService<INotificationIngestionService>();
        var nowUtc = DateTime.UtcNow;

        var warnedCount = await SendPreExpiryWarningsAsync(context, nowUtc, stoppingToken, notificationService, _logger);
        var releasedCount = await ReleaseExpiredReservationsAsync(context, nowUtc, stoppingToken, notificationService, _logger);

        if (warnedCount > 0 || releasedCount > 0)
        {
            _logger.LogInformation(
                "ReservationExpirationWorker pass completed: {WarnedCount} allocation(s) warned, {ReleasedCount} overdue allocation(s) released.",
                warnedCount,
                releasedCount);
        }
    }

    public static async Task<int> SendPreExpiryWarningsAsync(
        ApplicationDbContext context,
        DateTime nowUtc,
        CancellationToken cancellationToken = default,
        INotificationIngestionService? notificationService = null,
        ILogger? logger = null)
    {
        var warningCutoffUtc = nowUtc.AddHours(PreExpiryWarningHours);
        var fallbackReservedCutoffUtc = warningCutoffUtc.AddHours(-DefaultReservationHours);
        var fallbackExpiredCutoffUtc = nowUtc.AddHours(-DefaultReservationHours);

        var activeDispatchedAllocationIds = await GetActiveHandoverAllocationIdsAsync(context, nowUtc, cancellationToken);

        var candidates = await context.BloodAllocations
            .Include(a => a.Bag)
            .Include(a => a.Request)
                .ThenInclude(r => r!.Doctor)
            .Where(a =>
                a.Status == AllocationStatus.RESERVED &&
                a.ExpiryWarningNotifiedAt == null &&
                ((a.ReservationExpiresAt.HasValue && a.ReservationExpiresAt.Value > nowUtc && a.ReservationExpiresAt.Value <= warningCutoffUtc) ||
                 (!a.ReservationExpiresAt.HasValue && a.ReservedAt > fallbackExpiredCutoffUtc && a.ReservedAt <= fallbackReservedCutoffUtc)))
            .ToListAsync(cancellationToken);

        var toWarn = candidates
            .Where(a => !activeDispatchedAllocationIds.Contains(a.AllocationId))
            .ToList();

        if (toWarn.Count == 0)
        {
            return 0;
        }

        foreach (var allocation in toWarn)
        {
            allocation.ExpiryWarningNotifiedAt = nowUtc;
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            context.ChangeTracker.Clear();
            return 0;
        }

        if (notificationService != null)
        {
            foreach (var group in toWarn.GroupBy(a => a.RequestId))
            {
                var first = group.First();
                var req = first.Request;
                if (req == null) continue;

                var barcodes = group
                    .Where(a => a.Bag != null)
                    .Select(a => a.Bag!.Barcode)
                    .Distinct()
                    .ToList();
                var earliestExpiry = group.Min(GetEffectiveExpiresAt);
                var expiryVn = VietnamClock.ConvertUtcToVietnam(earliestExpiry);

                var title = $"Túi máu giữ chỗ cho phiếu {req.RequestCode} sắp hết hạn lĩnh";
                var content =
                    $"Phiếu {req.RequestCode} (người bệnh {req.PatientName}) có {group.Count()} túi máu đang giữ chỗ ({string.Join(", ", barcodes)}) sẽ tự động hủy giữ chỗ lúc {expiryVn:HH:mm dd/MM/yyyy} (còn dưới {PreExpiryWarningHours} giờ). Vui lòng hoàn tất lĩnh máu trước thời điểm này.";

                var dedupSuffix = $"{req.RequestId}:{earliestExpiry:yyyyMMddHH}";
                await NotifyClinicalAndCoordinationAsync(
                    notificationService,
                    req,
                    title,
                    content,
                    "RESERVATION_EXPIRING_SOON",
                    $"reservation-expiring:{dedupSuffix}",
                    cancellationToken,
                    logger);
            }
        }

        return toWarn.Count;
    }

    public static async Task<int> ReleaseExpiredReservationsAsync(
        ApplicationDbContext context,
        DateTime nowUtc,
        CancellationToken cancellationToken = default,
        INotificationIngestionService? notificationService = null,
        ILogger? logger = null)
    {
        var fallbackExpiredCutoffUtc = nowUtc.AddHours(-DefaultReservationHours);

        var activeHandoverAllocationIds = await GetActiveHandoverAllocationIdsAsync(context, nowUtc, cancellationToken);

        var overdueCandidates = await context.BloodAllocations
            .AsNoTracking()
            .Where(a =>
                a.Status == AllocationStatus.RESERVED &&
                ((a.ReservationExpiresAt.HasValue && a.ReservationExpiresAt.Value <= nowUtc) ||
                 (!a.ReservationExpiresAt.HasValue && a.ReservedAt <= fallbackExpiredCutoffUtc)))
            .Select(a => new { a.AllocationId, a.RequestId })
            .ToListAsync(cancellationToken);

        var overdueByRequest = overdueCandidates
            .Where(a => !activeHandoverAllocationIds.Contains(a.AllocationId))
            .GroupBy(a => a.RequestId)
            .ToList();

        if (overdueByRequest.Count == 0)
        {
            return 0;
        }

        var totalReleased = 0;

        foreach (var group in overdueByRequest)
        {
            var overdueIds = group.Select(x => x.AllocationId).ToHashSet();
            var releasedForRequest = await ReleaseOverdueForSingleRequestAsync(
                context,
                group.Key,
                overdueIds,
                nowUtc,
                notificationService,
                logger,
                cancellationToken);
            totalReleased += releasedForRequest;
        }

        return totalReleased;
    }

    private static async Task<int> ReleaseOverdueForSingleRequestAsync(
        ApplicationDbContext context,
        Guid requestId,
        HashSet<Guid> targetAllocationIds,
        DateTime nowUtc,
        INotificationIngestionService? notificationService,
        ILogger? logger,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var request = await context.BloodRequests
            .Include(r => r.Doctor)
                .ThenInclude(d => d!.Department)
            .Include(r => r.Items)
                .ThenInclude(i => i.ComponentType)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.Bag)
            .FirstOrDefaultAsync(r => r.RequestId == requestId, cancellationToken);

        if (request == null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return 0;
        }

        var activeHandoverIds = await GetActiveHandoverAllocationIdsAsync(context, nowUtc, cancellationToken);

        var overdueAllocations = request.Allocations
            .Where(a =>
                targetAllocationIds.Contains(a.AllocationId) &&
                a.Status == AllocationStatus.RESERVED &&
                GetEffectiveExpiresAt(a) <= nowUtc &&
                !activeHandoverIds.Contains(a.AllocationId))
            .ToList();

        if (overdueAllocations.Count == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return 0;
        }

        var oldRequestStatus = request.Status;
        var releasedComponentIds = new HashSet<Guid>();
        var bagTransitions = new List<(BloodBag Bag, BagStatus FromStatus, BagStatus ToStatus)>();
        var returnedAvailableBarcodes = new List<string>();
        var lockedExpiredBarcodes = new List<string>();

        foreach (var allocation in overdueAllocations)
        {
            allocation.Status = AllocationStatus.CANCELLED;

            var bag = allocation.Bag;
            if (bag == null) continue;

            releasedComponentIds.Add(bag.ComponentTypeId);

            if (bag.Status == BagStatus.RESERVED)
            {
                if (bag.ExpiredAt > nowUtc)
                {
                    bag.Status = BagStatus.AVAILABLE;
                    bagTransitions.Add((bag, BagStatus.RESERVED, BagStatus.AVAILABLE));
                    returnedAvailableBarcodes.Add(bag.Barcode);
                }
                else
                {
                    bag.Status = BagStatus.LOCKED;
                    if (string.IsNullOrWhiteSpace(bag.DiscardReason))
                    {
                        bag.DiscardReason = "EXPIRED";
                    }
                    bagTransitions.Add((bag, BagStatus.RESERVED, BagStatus.LOCKED));
                    lockedExpiredBarcodes.Add(bag.Barcode);
                }
            }
        }

        RecalculateRequestAllocationState(request, releasedComponentIds);

        var releasedVolumeMl = overdueAllocations.Sum(a => a.Bag?.VolumeMl ?? 0);
        var auditLog = new AuditLog
        {
            TableName = "blood_requests",
            RecordId = request.RequestId,
            ActionType = ActionType.STATUS_CHANGE,
            OldState = JsonSerializer.Serialize(new
            {
                requestStatus = oldRequestStatus.ToString(),
                releasedAllocationCount = overdueAllocations.Count,
                releasedVolumeMl
            }),
            NewState = JsonSerializer.Serialize(new
            {
                requestStatus = request.Status.ToString(),
                releasedAllocationIds = overdueAllocations.Select(a => a.AllocationId).ToList(),
                returnedAvailableBarcodes,
                lockedExpiredBarcodes,
                items = request.Items.Select(i => new
                {
                    i.RequestItemId,
                    i.AllocatedUnits,
                    i.AllocatedVolumeMl,
                    i.IsFulfilledWithinTolerance
                }).ToList()
            }),
            PerformedBy = null,
            ChangeReason = AuditLogHelper.TruncateSafe(
                $"Tự động hủy giữ chỗ quá hạn {DefaultReservationHours} giờ cho {overdueAllocations.Count} túi máu ({releasedVolumeMl} ml) của phiếu {request.RequestCode}. " +
                $"Hoàn kho khả dụng: {returnedAvailableBarcodes.Count} túi; khóa do hết hạn sử dụng: {lockedExpiredBarcodes.Count} túi."),
            CreatedAt = nowUtc
        };

        context.AuditLogs.Add(auditLog);

        try
        {
            await context.SaveChangesAsync(cancellationToken);

            foreach (var (bag, fromStatus, toStatus) in bagTransitions)
            {
                var note = toStatus == BagStatus.AVAILABLE
                    ? $"Tự động nhả giữ chỗ quá hạn {DefaultReservationHours} giờ từ phiếu {request.RequestCode} về trạng thái sẵn sàng cấp phát."
                    : $"Tự động hủy giữ chỗ quá hạn {DefaultReservationHours} giờ từ phiếu {request.RequestCode} và tạm khóa do túi máu đã hết hạn sử dụng.";

                context.BloodBagStatusLogs.Add(new BloodBagStatusLog
                {
                    BagId = bag.BagId,
                    FromStatus = fromStatus,
                    ToStatus = toStatus,
                    PerformedById = null,
                    AuditLogId = auditLog.LogId,
                    ReasonCode = "RESERVATION_EXPIRED",
                    Notes = AuditLogHelper.TruncateSafe(note),
                    CreatedAt = nowUtc
                });
            }

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            context.ChangeTracker.Clear();
            return 0;
        }

        if (notificationService != null)
        {
            var allBarcodes = overdueAllocations
                .Where(a => a.Bag != null)
                .Select(a => a.Bag!.Barcode)
                .Distinct()
                .ToList();
            var statusNote = oldRequestStatus == RequestStatus.READY && request.Status == RequestStatus.PENDING
                ? " Phiếu yêu cầu đã được chuyển lại trạng thái chờ điều phối để chọn túi thay thế nếu vẫn còn nhu cầu."
                : string.Empty;

            var title = $"Đã tự động hủy giữ chỗ quá hạn trên phiếu {request.RequestCode}";
            var content =
                $"{overdueAllocations.Count} túi máu ({string.Join(", ", allBarcodes)} - {releasedVolumeMl} ml) giữ chỗ cho người bệnh {request.PatientName} đã quá hạn {DefaultReservationHours} giờ chưa lĩnh nên được hệ thống tự động giải phóng về kho.{statusNote}";

            await NotifyClinicalAndCoordinationAsync(
                notificationService,
                request,
                title,
                content,
                "RESERVATION_EXPIRED_RELEASED",
                $"reservation-released:{request.RequestId}:{nowUtc:yyyyMMddHHmm}",
                cancellationToken,
                logger);
        }

        return overdueAllocations.Count;
    }

    private static void RecalculateRequestAllocationState(BloodRequest request, HashSet<Guid> releasedComponentIds)
    {
        var activeAllocations = request.Allocations
            .Where(a => a.Status is AllocationStatus.RESERVED or AllocationStatus.ISSUED or AllocationStatus.COMPLETED)
            .ToList();

        foreach (var item in request.Items)
        {
            var itemAllocations = activeAllocations
                .Where(a => a.Bag != null && a.Bag.ComponentTypeId == item.ComponentTypeId)
                .ToList();

            item.AllocatedUnits = itemAllocations.Count;
            item.AllocatedVolumeMl = itemAllocations.Sum(a => a.Bag?.VolumeMl ?? 0);

            if (releasedComponentIds.Contains(item.ComponentTypeId))
            {
                item.IsFulfilledWithinTolerance = false;
            }
        }

        if (request.Status == RequestStatus.READY &&
            !request.Items.All(i => BloodVolumeAllocationPolicy.IsItemFulfilled(i, i.ComponentType?.TypeCode)))
        {
            request.Status = RequestStatus.PENDING;
        }
    }

    private static async Task<HashSet<Guid>> GetActiveHandoverAllocationIdsAsync(
        ApplicationDbContext context,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var ids = await context.BloodHandoverSessionItems
            .AsNoTracking()
            .Where(si =>
                si.HandoverSession != null &&
                (si.HandoverSession.Status == HandoverSessionStatus.PREPARING ||
                 si.HandoverSession.Status == HandoverSessionStatus.DISPATCHED) &&
                si.HandoverSession.ExpiresAt > nowUtc)
            .Select(si => si.AllocationId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return ids.ToHashSet();
    }

    private static async Task NotifyClinicalAndCoordinationAsync(
        INotificationIngestionService notificationService,
        BloodRequest request,
        string title,
        string content,
        string notificationType,
        string deduplicationKeyBase,
        CancellationToken cancellationToken,
        ILogger? logger)
    {
        try
        {
            var departmentId = request.Doctor?.DepartmentId;
            if (departmentId.HasValue || request.DoctorId.HasValue)
            {
                await notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: title,
                    Content: content,
                    NotificationType: notificationType,
                    SourceModule: "Clinical",
                    UserIds: request.DoctorId.HasValue ? new[] { request.DoctorId.Value } : null,
                    PermissionCode: "BLOOD_HANDOVER_EDIT",
                    DepartmentId: departmentId,
                    SourceEventId: request.RequestId,
                    DeduplicationKeyPrefix: $"{deduplicationKeyBase}:clin",
                    ResourceType: "BLOOD_REQUEST",
                    ResourceId: request.RequestId,
                    ActionPath: "/clinical/requests",
                    Priority: NotificationPriority.Normal,
                    RequiresAck: false), cancellationToken);
            }

            await notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                Title: title,
                Content: content,
                NotificationType: notificationType,
                SourceModule: "Clinical",
                PermissionCode: "BLOOD_REQUEST_APPROVE",
                SourceEventId: request.RequestId,
                DeduplicationKeyPrefix: $"{deduplicationKeyBase}:bbnk",
                ResourceType: "BLOOD_REQUEST",
                ResourceId: request.RequestId,
                ActionPath: "/coordination/handover",
                Priority: NotificationPriority.Normal,
                RequiresAck: false), cancellationToken);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Không thể gửi thông báo giữ chỗ ({NotificationType}) cho phiếu {RequestCode}.", notificationType, request.RequestCode);
        }
    }
}
