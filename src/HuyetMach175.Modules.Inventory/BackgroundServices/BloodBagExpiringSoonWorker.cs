using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HuyetMach175.Modules.Inventory.BackgroundServices;

/// <summary>
/// Worker chạy định kỳ mỗi 4 giờ để quét các túi máu AVAILABLE sắp hết hạn
/// (PLT <= 48 giờ; WB/PRBC <= 7 ngày) và gửi cảnh báo tổng hợp theo ngày tới KTV Kho & Trưởng khoa NHM.
/// </summary>
public class BloodBagExpiringSoonWorker : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromHours(4);
    private static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(45);

    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<BloodBagExpiringSoonWorker> _logger;

    public BloodBagExpiringSoonWorker(
        IServiceProvider serviceProvider,
        ILogger<BloodBagExpiringSoonWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("BloodBagExpiringSoonWorker started. Scan interval: {Hours}h.", ScanInterval.TotalHours);

        try
        {
            await Task.Delay(StartupDelay, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(ScanInterval);
        do
        {
            try
            {
                await RunScanAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi quét cảnh báo túi máu cận hạn.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunScanAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var notificationService = scope.ServiceProvider.GetService<INotificationIngestionService>();
        if (notificationService == null)
        {
            return;
        }

        var nowUtc = DateTime.UtcNow;
        var pltThreshold = nowUtc.AddHours(48);
        var rbcThreshold = nowUtc.AddDays(7);

        var candidates = await context.BloodBags
            .AsNoTracking()
            .Include(b => b.ComponentType)
            .Where(b =>
                b.Status == BagStatus.AVAILABLE &&
                b.ExpiredAt > nowUtc &&
                b.ComponentType != null &&
                ((b.ComponentType.TypeCode == ComponentCode.PLT && b.ExpiredAt <= pltThreshold) ||
                 ((b.ComponentType.TypeCode == ComponentCode.PRBC || b.ComponentType.TypeCode == ComponentCode.WB) &&
                  b.ExpiredAt <= rbcThreshold)))
            .OrderBy(b => b.ExpiredAt)
            .Select(b => new
            {
                b.Barcode,
                TypeCode = b.ComponentType!.TypeCode,
                b.ExpiredAt
            })
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return;
        }

        var pltCount = candidates.Count(c => c.TypeCode == ComponentCode.PLT);
        var rbcCount = candidates.Count - pltCount;
        var sampleBarcodes = string.Join(", ", candidates.Take(5).Select(c => $"{c.Barcode} ({c.TypeCode})"));
        var moreSuffix = candidates.Count > 5 ? $" và {candidates.Count - 5} túi khác" : string.Empty;

        var parts = new List<string>();
        if (pltCount > 0) parts.Add($"{pltCount} túi Tiểu cầu (PLT) còn <= 48 giờ");
        if (rbcCount > 0) parts.Add($"{rbcCount} túi Hồng cầu/Máu toàn phần (PRBC/WB) còn <= 7 ngày");

        var localDate = VietnamClock.ConvertUtcToVietnam(nowUtc).ToString("yyyy-MM-dd");

        await notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
            Title: $"Cảnh báo cận hạn ngày {localDate}: {candidates.Count} túi máu cần ưu tiên cấp phát",
            Content: $"Hiện kho có {string.Join(" và ", parts)}. Ưu tiên FEFO cho các túi: {sampleBarcodes}{moreSuffix}.",
            NotificationType: "BLOOD_BAG_EXPIRING_SOON",
            SourceModule: "Inventory",
            RoleCodes: new[] { "INVENTORY_TECH", "BB_HEAD" },
            PermissionCode: "INVENTORY_EDIT",
            DeduplicationKeyPrefix: $"expiring-soon-digest:{localDate}",
            ActionPath: "/inventory/expiring",
            Priority: NotificationPriority.Normal,
            EnqueueEmail: true,
            EmailCategoryLabel: "Cảnh báo túi máu cận hạn",
            EmailCtaLabel: "Xem danh sách cận hạn",
            RequiresAck: false), cancellationToken);

        _logger.LogInformation(
            "Sent daily expiring-soon notification digest for {Total} blood bags (PLT={Plt}, RBC/WB={Rbc}).",
            candidates.Count,
            pltCount,
            rbcCount);
    }
}
