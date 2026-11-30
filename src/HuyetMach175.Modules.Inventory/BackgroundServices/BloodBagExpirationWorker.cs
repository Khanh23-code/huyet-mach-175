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

namespace HuyetMach175.Modules.Inventory.BackgroundServices;

public class BloodBagExpirationWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<BloodBagExpirationWorker> _logger;

    public BloodBagExpirationWorker(IServiceProvider serviceProvider, ILogger<BloodBagExpirationWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("BloodBagExpirationWorker is starting.");

        await CheckAndLockExpiredBagsAsync();

        while (!stoppingToken.IsCancellationRequested)
        {
            // Calculate delay until next 00:00:00 (Vietnam Time UTC+7)
            var nowVn = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, GetVietnamTimeZone());
            var tomorrowMidnightVn = nowVn.Date.AddDays(1);
            var delay = tomorrowMidnightVn - nowVn;

            if (delay <= TimeSpan.Zero)
            {
                delay = TimeSpan.FromMinutes(1);
            }

            _logger.LogInformation("BloodBagExpirationWorker scheduled next run in {DelayHours:0.##} hours at {NextRun}.", delay.TotalHours, tomorrowMidnightVn);

            try
            {
                await Task.Delay(delay, stoppingToken);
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

            var expiredBags = await context.BloodBags
                .Include(b => b.Location)
                .Where(b => b.ExpiredAt <= now &&
                            b.Status != BagStatus.LOCKED &&
                            b.Status != BagStatus.DISCARDED &&
                            b.Status != BagStatus.TRANSFUSED &&
                            b.Status != BagStatus.PROCESSED)
                .ToListAsync();

            if (expiredBags.Count == 0)
            {
                return 0;
            }

            _logger.LogInformation("Found {Count} expired blood bag(s) to automatically lock.", expiredBags.Count);

            var bagsRequiringRelocation = new List<BloodBag>();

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

                bag.Status = BagStatus.LOCKED;
                bag.DiscardReason = "EXPIRED";

                var locationLabel = bag.Location != null
                    ? $"{bag.Location.RefrigeratorName} - {bag.Location.ShelfNumber} ({bag.Location.Zone})"
                    : "Chưa phân bổ vị trí";

                var changeReason = requiresZoneRelocation
                    ? $"Hệ thống tự động khóa do hết hạn ({bag.ExpiredAt:dd/MM/yyyy HH:mm}). Cảnh báo lệch phân vùng tại '{locationLabel}', cần chuyển sang tủ chờ hủy (DISPOSAL_HOLD)."
                    : $"Hệ thống tự động tạm khóa do hết hạn sử dụng vào lúc {bag.ExpiredAt:dd/MM/yyyy HH:mm}.";

                var statusNote = requiresZoneRelocation
                    ? $"Tự động khóa do hết hạn lúc 00:00. Cảnh báo: cần chuyển vật lý từ {currentZone} sang tủ chờ hủy (DISPOSAL_HOLD)."
                    : "Hệ thống tự động tạm khóa do hết hạn sử dụng lúc 00:00";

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
                        discardReason = "EXPIRED",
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
                await context.SaveChangesAsync();

                var statusLog = new BloodBagStatusLog
                {
                    BagId = bag.BagId,
                    FromStatus = oldStatus,
                    ToStatus = BagStatus.LOCKED,
                    PerformedById = null,
                    AuditLogId = auditLog.LogId,
                    Notes = Truncate255(statusNote),
                    CreatedAt = now
                };
                context.BloodBagStatusLogs.Add(statusLog);
            }

            await context.SaveChangesAsync();
            _logger.LogInformation(
                "Successfully locked {Count} expired blood bag(s) ({RelocationCount} requiring physical zone relocation).",
                expiredBags.Count,
                bagsRequiringRelocation.Count);

            if (notificationService != null && bagsRequiringRelocation.Count > 0)
            {
                await NotifyZoneRelocationRequiredAsync(notificationService, bagsRequiringRelocation, now);
            }

            return expiredBags.Count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while checking and locking expired blood bags.");
            return 0;
        }
    }

    private async Task NotifyZoneRelocationRequiredAsync(
        INotificationIngestionService notificationService,
        List<BloodBag> bagsRequiringRelocation,
        DateTime nowUtc)
    {
        try
        {
            var localDate = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, GetVietnamTimeZone()).ToString("yyyy-MM-dd");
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
                    Priority: NotificationPriority.Critical));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send zone relocation notifications for expired blood bags.");
        }
    }

    private static string Truncate255(string value) =>
        value.Length <= 255 ? value : value[..255];

    private static TimeZoneInfo GetVietnamTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"); // Windows
        }
        catch
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"); // Linux/macOS
            }
            catch
            {
                return TimeZoneInfo.CreateCustomTimeZone("UTC+7", TimeSpan.FromHours(7), "Vietnam Standard Time", "Vietnam Standard Time");
            }
        }
    }
}