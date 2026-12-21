using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Inventory.DTOs.Common;
using HuyetMach175.Modules.Inventory.DTOs.LabTests;
using HuyetMach175.Modules.Inventory.Mappings;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using HuyetMach175.SharedKernel.Notifications;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HuyetMach175.Modules.Inventory.Services;

public class LabTestsService : ILabTestsService
{
    private readonly ApplicationDbContext _context;
    private readonly INotificationIngestionService? _notificationService;
    private readonly ILogger<LabTestsService>? _logger;

    public LabTestsService(
        ApplicationDbContext context,
        INotificationIngestionService? notificationService = null,
        ILogger<LabTestsService>? logger = null)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<PagedResult<LabTestQueueItemDto>> GetLabTestQueueAsync(LabTestQueueFilterDto filter)
    {
        if (filter.PageNumber < 1)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Số trang (pageNumber) phải lớn hơn hoặc bằng 1.");
        }

        if (filter.PageSize < 1 || filter.PageSize > 100)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Kích thước trang (pageSize) phải nằm trong khoảng từ 1 đến 100.");
        }

        if (!BagSourceTypes.IsValidFilter(filter.SourceType))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "sourceType chỉ nhận CAMPAIGN, WALK_IN hoặc EXTERNAL.");
        }

        var now = DateTime.UtcNow;

        var query = _context.BloodBags
            .AsNoTracking()
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .IncludeSource()
            .Where(b => b.Status == BagStatus.READY_TESTING && !b.TestResults.Any())
            .ApplySourceFilter(filter.SourceType)
            .ApplyQueueSearch(filter.Search);

        var totalCount = await query.CountAsync();

        // Túi sắp / đã hết hạn lên đầu để ưu tiên xử lý
        var entities = await query
            .OrderBy(b => b.ExpiredAt)
            .ThenBy(b => b.BagId)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var items = entities.Select(b =>
        {
            var donor = b.Session?.Appointment?.Donor;
            var group = BloodBagMappings.FormatBloodGroup(b.BloodType, b.RhFactor);

            return new LabTestQueueItemDto
            {
                BagId = b.BagId,
                Barcode = b.Barcode,
                DonorCode = donor?.CitizenId,
                DonorName = donor?.FullName,
                ComponentTypeCode = b.ComponentType?.TypeCode.ToString() ?? string.Empty,
                ComponentTypeName = b.ComponentType?.TypeName ?? string.Empty,
                VolumeMl = b.VolumeMl,
                ExpectedBloodType = b.BloodType.ToString(),
                ExpectedRhFactor = b.RhFactor.ToString(),
                ExpectedBloodGroup = group,
                StorageLocationId = b.LocationId,
                StorageLocationName = b.Location != null ? $"{b.Location.RefrigeratorName} - {b.Location.ShelfNumber}" : null,
                CollectedAt = b.CollectedAt,
                ExpiredAt = b.ExpiredAt,
                IsExpired = b.ExpiredAt <= now,
                Status = b.Status.ToString(),
                Source = b.ToSourceDto()
            };
        }).ToList();

        return new PagedResult<LabTestQueueItemDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<LabTestResultDto> RecordLabTestAsync(RecordLabTestRequest request, Guid userId, string? ipAddress)
    {
        var identifier = !string.IsNullOrWhiteSpace(request.Barcode)
            ? request.Barcode.Trim()
            : request.BagId?.Trim();

        if (string.IsNullOrWhiteSpace(identifier))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã định danh túi máu (barcode hoặc bagId) là bắt buộc.");
        }

        var rawAntibodyResult = request.IrregularAntibody ?? request.MalariaResult;
        if (!rawAntibodyResult.HasValue)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Kết quả sàng lọc kháng thể bất thường (IrregularAntibody) là bắt buộc, không được bỏ trống.");
        }

        var antibodyResult = rawAntibodyResult.Value;
        Guid? parsedBagId = Guid.TryParse(identifier, out var parsedId) ? parsedId : null;

        var bloodBag = await _context.BloodBags
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .Include(b => b.Session)
                .ThenInclude(s => s!.Appointment)
                    .ThenInclude(a => a!.Donor)
            .FirstOrDefaultAsync(b => b.Barcode == identifier || (parsedBagId.HasValue && b.BagId == parsedBagId.Value));

        if (bloodBag == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy túi máu với mã '{identifier}'.");
        }

        if (bloodBag.Status != BagStatus.READY_TESTING)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu đang ở trạng thái '{bloodBag.Status}', không hợp lệ để xét nghiệm. Chỉ túi máu ở trạng thái 'READY_TESTING' mới được phép nhập kết quả.");
        }

        if (bloodBag.ExpiredAt <= DateTime.UtcNow)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Túi máu '{bloodBag.Barcode}' đã hết hạn sử dụng, không thể xét nghiệm. Vui lòng lập biên bản tiêu hủy.");
        }

        var alreadyTested = await _context.BloodTestResults.AnyAsync(tr => tr.BagId == bloodBag.BagId);
        if (alreadyTested)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu '{bloodBag.Barcode}' đã có kết quả xét nghiệm trước đó trong hệ thống.");
        }

        bool isPassed = request.HivResult == TestResult.NEGATIVE &&
                        request.HbvResult == TestResult.NEGATIVE &&
                        request.HcvResult == TestResult.NEGATIVE &&
                        request.SyphilisResult == TestResult.NEGATIVE &&
                        antibodyResult == TestResult.NEGATIVE;

        var conclusion = isPassed ? OverallConclusion.PASSED : OverallConclusion.FAILED;
        var now = DateTime.UtcNow;

        var oldBloodType = bloodBag.BloodType.ToString();
        var oldRhFactor = bloodBag.RhFactor.ToString();

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var testResult = new BloodTestResult
        {
            BagId = bloodBag.BagId,
            TechnicianId = userId,
            HivResult = request.HivResult,
            HbvResult = request.HbvResult,
            HcvResult = request.HcvResult,
            SyphilisResult = request.SyphilisResult,
            IrregularAntibody = antibodyResult,
            ConfirmedBloodType = request.ConfirmedBloodType,
            ConfirmedRh = request.ConfirmedRhFactor,
            OverallConclusion = conclusion,
            TestedAt = now
        };

        _context.BloodTestResults.Add(testResult);

        string changeReason;
        string userMessage;

        if (isPassed)
        {
            bloodBag.Status = BagStatus.TESTED_PASSED;
            bloodBag.BloodType = request.ConfirmedBloodType;
            bloodBag.RhFactor = request.ConfirmedRhFactor;

            var donor = bloodBag.Session?.Appointment?.Donor;
            if (donor != null)
            {
                donor.BloodType = request.ConfirmedBloodType;
                donor.RhFactor = request.ConfirmedRhFactor;
            }

            var confirmedGroup = $"{(bloodBag.BloodType == BloodType.AB ? "AB" : bloodBag.BloodType.ToString())}{(bloodBag.RhFactor == RhFactor.POSITIVE ? "+" : "-")}";
            changeReason = $"Xét nghiệm vi sinh và định nhóm máu đạt chuẩn (PASSED). Nhóm máu khẳng định: {confirmedGroup}. Trạng thái túi chuyển sang TESTED_PASSED.";
            userMessage = $"Ghi nhận kết quả xét nghiệm thành công. Túi máu {bloodBag.Barcode} đạt chuẩn an toàn truyền máu (PASSED) và chuyển sang trạng thái TESTED_PASSED.";
        }
        else
        {
            var failedIndicators = new List<string>();
            if (request.HivResult == TestResult.POSITIVE) failedIndicators.Add("HIV");
            if (request.HbvResult == TestResult.POSITIVE) failedIndicators.Add("HBV");
            if (request.HcvResult == TestResult.POSITIVE) failedIndicators.Add("HCV");
            if (request.SyphilisResult == TestResult.POSITIVE) failedIndicators.Add("Giang mai");
            if (antibodyResult == TestResult.POSITIVE) failedIndicators.Add("Kháng thể bất thường");
            var failureDetails = string.Join(", ", failedIndicators);

            bloodBag.Status = BagStatus.LOCKED;
            bloodBag.DiscardReason = $"Xét nghiệm vi sinh dương tính: {failureDetails}";

            var donor = bloodBag.Session?.Appointment?.Donor;
            var donorInfo = donor != null ? $" Người hiến: {donor.FullName} (CCCD: {donor.CitizenId})." : string.Empty;
            var needsRelocation = bloodBag.RequiresZoneRelocation();
            var relocationHint = needsRelocation
                ? $" Cần điều chuyển vật lý khỏi '{bloodBag.Location!.RefrigeratorName} - {bloodBag.Location.ShelfNumber}' ({bloodBag.Location.Zone}) sang tủ cách ly chờ hủy (DISPOSAL_HOLD)."
                : string.Empty;
            changeReason = $"CẢNH BÁO BỆNH TRUYỀN NHIỄM: Túi máu {bloodBag.Barcode} có kết quả FAILED ({failureDetails}). Túi máu bị KHÓA (LOCKED) chờ hội đồng duyệt hủy.{donorInfo}";
            userMessage = $"CẢNH BÁO: Túi máu {bloodBag.Barcode} không đạt chuẩn an toàn do phát hiện dương tính với: {failureDetails}. Túi máu đã được KHÓA (LOCKED) niêm phong cách ly.{relocationHint}";
        }

        var requiresZoneRelocation = bloodBag.RequiresZoneRelocation();

        var truncatedChangeReason = AuditLogHelper.TruncateSafe(changeReason);

        var auditLog = new AuditLog
        {
            TableName = "blood_bags",
            RecordId = bloodBag.BagId,
            ActionType = ActionType.STATUS_CHANGE,
            OldState = JsonSerializer.Serialize(new
            {
                status = BagStatus.READY_TESTING.ToString(),
                bloodType = oldBloodType,
                rhFactor = oldRhFactor
            }),
            NewState = JsonSerializer.Serialize(new
            {
                status = bloodBag.Status.ToString(),
                bloodType = bloodBag.BloodType.ToString(),
                rhFactor = bloodBag.RhFactor.ToString(),
                overallConclusion = conclusion.ToString(),
                discardReason = bloodBag.DiscardReason,
                locationZone = bloodBag.Location?.Zone.ToString(),
                requiresZoneRelocation
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = truncatedChangeReason,
            CreatedAt = now
        };

        _context.AuditLogs.Add(auditLog);
        _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
            bloodBag.BagId,
            BagStatus.READY_TESTING,
            bloodBag.Status,
            userId,
            auditLog.LogId,
            truncatedChangeReason,
            now));

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        if (!isPassed && _notificationService != null)
        {
            try
            {
                var locationText = bloodBag.Location != null
                    ? $"{bloodBag.Location.RefrigeratorName} - {bloodBag.Location.ShelfNumber} (phân khu {bloodBag.Location.Zone})"
                    : "Chưa gán vị trí tủ";

                await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: $"[KHẨN TTI+] Túi máu {bloodBag.Barcode} dương tính - Cần cách ly ngay",
                    Content: $"Túi máu {bloodBag.Barcode} có kết quả xét nghiệm KHÔNG ĐẠT ({bloodBag.DiscardReason}). Vị trí hiện tại: {locationText}. Túi đã bị khóa LOCKED trên hệ thống; đề nghị rút vật lý sang tủ cách ly chờ hủy (DISPOSAL_HOLD) ngay lập tức.",
                    NotificationType: "LAB_TEST_TTI_POSITIVE",
                    SourceModule: "Inventory",
                    RoleCodes: new[] { "INVENTORY_TECH", "BB_HEAD" },
                    PermissionCode: "INVENTORY_EDIT",
                    SourceEventId: testResult.TestId,
                    DeduplicationKeyPrefix: $"lab-tti-positive:{bloodBag.BagId}:{testResult.TestId}",
                    ResourceType: "BLOOD_BAG",
                    ResourceId: bloodBag.BagId,
                    ActionPath: "/inventory/stock",
                    Priority: NotificationPriority.Critical,
                    EnqueueEmail: true,
                    EmailCategoryLabel: "Cảnh báo an toàn truyền máu (TTI+)",
                    EmailCtaLabel: "Kiểm tra tồn kho & cách ly túi",
                    RequiresAck: true));
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Không thể gửi cảnh báo TTI+ cho túi máu {Barcode}.", bloodBag.Barcode);
            }
        }

        var technician = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId);
        var technicianName = technician?.FullName ?? $"KTV #{userId}";
        var finalConfirmedGroup = $"{(request.ConfirmedBloodType == BloodType.AB ? "AB" : request.ConfirmedBloodType.ToString())}{(request.ConfirmedRhFactor == RhFactor.POSITIVE ? "+" : "-")}";

        return new LabTestResultDto
        {
            TestId = testResult.TestId,
            BagId = bloodBag.BagId,
            Barcode = bloodBag.Barcode,
            HivResult = testResult.HivResult.ToString(),
            HbvResult = testResult.HbvResult.ToString(),
            HcvResult = testResult.HcvResult.ToString(),
            SyphilisResult = testResult.SyphilisResult.ToString(),
            IrregularAntibody = testResult.IrregularAntibody.ToString(),
            ConfirmedBloodType = testResult.ConfirmedBloodType.ToString(),
            ConfirmedRhFactor = testResult.ConfirmedRh.ToString(),
            ConfirmedBloodGroup = finalConfirmedGroup,
            OverallConclusion = testResult.OverallConclusion.ToString(),
            NewBagStatus = bloodBag.Status.ToString(),
            DiscardReason = bloodBag.DiscardReason,
            LocationZone = bloodBag.Location?.Zone,
            RequiresZoneRelocation = requiresZoneRelocation,
            TechnicianId = userId,
            TechnicianName = technicianName,
            TestedAt = now,
            Message = userMessage
        };
    }

    public async Task<LabTestResultDto> GetLabTestByBagIdentifierAsync(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã định danh túi máu (barcode hoặc bagId) không được để trống.");
        }

        var trimmed = identifier.Trim();
        Guid? parsedBagId = Guid.TryParse(trimmed, out var parsedId) ? parsedId : null;

        var bloodBag = await _context.BloodBags
            .AsNoTracking()
            .Include(b => b.Location)
            .Include(b => b.TestResults)
                .ThenInclude(tr => tr.Technician)
            .FirstOrDefaultAsync(b => b.Barcode == trimmed || (parsedBagId.HasValue && b.BagId == parsedBagId.Value));

        if (bloodBag == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy túi máu với mã '{trimmed}'.");
        }

        var testResult = bloodBag.TestResults
            .OrderByDescending(tr => tr.TestedAt)
            .FirstOrDefault();

        if (testResult == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Túi máu '{bloodBag.Barcode}' hiện chưa có kết quả xét nghiệm.");
        }

        var confirmedGroup = $"{(testResult.ConfirmedBloodType == BloodType.AB ? "AB" : testResult.ConfirmedBloodType.ToString())}{(testResult.ConfirmedRh == RhFactor.POSITIVE ? "+" : "-")}";
        var technicianName = testResult.Technician?.FullName ?? $"KTV #{testResult.TechnicianId}";

        return new LabTestResultDto
        {
            TestId = testResult.TestId,
            BagId = bloodBag.BagId,
            Barcode = bloodBag.Barcode,
            HivResult = testResult.HivResult.ToString(),
            HbvResult = testResult.HbvResult.ToString(),
            HcvResult = testResult.HcvResult.ToString(),
            SyphilisResult = testResult.SyphilisResult.ToString(),
            IrregularAntibody = testResult.IrregularAntibody.ToString(),
            ConfirmedBloodType = testResult.ConfirmedBloodType.ToString(),
            ConfirmedRhFactor = testResult.ConfirmedRh.ToString(),
            ConfirmedBloodGroup = confirmedGroup,
            OverallConclusion = testResult.OverallConclusion.ToString(),
            NewBagStatus = bloodBag.Status.ToString(),
            DiscardReason = bloodBag.DiscardReason,
            LocationZone = bloodBag.Location?.Zone,
            RequiresZoneRelocation = bloodBag.RequiresZoneRelocation(),
            TechnicianId = testResult.TechnicianId,
            TechnicianName = technicianName,
            TestedAt = testResult.TestedAt,
            Message = $"Kết quả xét nghiệm túi máu {bloodBag.Barcode} ({testResult.OverallConclusion})."
        };
    }
}