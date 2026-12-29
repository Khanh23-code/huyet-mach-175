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
    private const int SerumRetentionYears = 2;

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
        ValidatePagingAndSource(filter);

        var now = DateTime.UtcNow;

        var query = _context.BloodBags
            .AsNoTracking()
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .IncludeSource()
            .Where(b =>
                b.Status == BagStatus.READY_TESTING &&
                !b.IsExternal &&
                b.ExternalUnitName == null &&
                !b.TestResults.Any() &&
                !b.IsConfirmatoryTyped)
            .ApplySourceFilter(filter.SourceType)
            .ApplyQueueSearch(filter.Search);

        var totalCount = await query.CountAsync();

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
            string? donorConfirmedGroup = donor != null && donor.IsLabConfirmedBloodGroup && donor.BloodType.HasValue && donor.RhFactor.HasValue
                ? BloodBagMappings.FormatBloodGroup(donor.BloodType.Value, donor.RhFactor.Value)
                : null;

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
                IsDonorLabConfirmedBloodGroup = donor?.IsLabConfirmedBloodGroup ?? false,
                DonorConfirmedBloodGroup = donorConfirmedGroup,
                IsExternal = b.IsExternal || !string.IsNullOrWhiteSpace(b.ExternalUnitName),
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

    public async Task<PagedResult<LabTestResultDto>> GetPendingApprovalTestsAsync(LabTestQueueFilterDto filter)
    {
        ValidatePagingAndSource(filter);

        var query = _context.BloodTestResults
            .AsNoTracking()
            .Include(tr => tr.Technician)
            .Include(tr => tr.ApprovedByUser)
            .Include(tr => tr.Bag)
                .ThenInclude(b => b!.ComponentType)
            .Include(tr => tr.Bag)
                .ThenInclude(b => b!.Location)
            .Include(tr => tr.Bag)
                .ThenInclude(b => b!.Session)
                    .ThenInclude(s => s!.Appointment)
                        .ThenInclude(a => a!.Donor)
            .Where(tr => tr.ApprovedAt == null);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(tr =>
                (tr.Bag != null && EF.Functions.ILike(tr.Bag.Barcode, $"%{kw}%")) ||
                (tr.Bag != null && tr.Bag.Session != null && tr.Bag.Session.Appointment != null &&
                 tr.Bag.Session.Appointment.Donor != null &&
                 EF.Functions.ILike(tr.Bag.Session.Appointment.Donor.FullName, $"%{kw}%")));
        }

        var totalCount = await query.CountAsync();

        var records = await query
            .OrderByDescending(tr => tr.HasBloodGroupDiscrepancy)
            .ThenByDescending(tr => tr.TestedAt)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var items = records
            .Where(tr => tr.Bag != null)
            .Select(tr => ToDto(tr, tr.Bag!, $"Kết quả xét nghiệm túi {tr.Bag!.Barcode} đang chờ Trưởng khoa phê duyệt."))
            .ToList();

        return new PagedResult<LabTestResultDto>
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

        ValidateRecordRequest(request);

        var malaria = request.MalariaResult!.Value;
        var antibody = request.IrregularAntibody!.Value;
        var natHiv = request.NatHiv!.Value;
        var natHbv = request.NatHbv!.Value;
        var natHcv = request.NatHcv!.Value;
        var aboForward = request.AboForward!.Value;
        var aboReverse = request.AboReverse!.Value;

        var effectiveAbo = aboForward;
        var effectiveRh = request.ConfirmedRhFactor == RhFactor.NEGATIVE && request.WeakDResult == TestResult.POSITIVE
            ? RhFactor.POSITIVE
            : request.ConfirmedRhFactor;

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
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Túi máu đang ở trạng thái '{BloodBagMappings.FormatLifecycleStatusLabel(bloodBag.Status)}', chỉ túi đang chờ xét nghiệm mới được nhập kết quả.");
        }

        var now = DateTime.UtcNow;
        if (bloodBag.ExpiredAt <= now)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Túi máu '{bloodBag.Barcode}' đã hết hạn sử dụng, không thể xét nghiệm. Vui lòng lập biên bản tiêu hủy.");
        }

        if (await _context.BloodTestResults.AnyAsync(tr => tr.BagId == bloodBag.BagId))
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Túi máu '{bloodBag.Barcode}' đã có kết quả xét nghiệm trước đó trong hệ thống.");
        }

        var (conclusion, positiveLabels, grayzoneLabels) = EvaluateScreeningConclusion(
            request.HivResult, request.HbvResult, request.HcvResult, request.SyphilisResult,
            malaria, antibody, natHiv, natHbv, natHcv, request.WeakDResult);

        var donor = bloodBag.Session?.Appointment?.Donor;
        var hasBloodGroupDiscrepancy = donor != null &&
            donor.IsLabConfirmedBloodGroup &&
            donor.BloodType.HasValue &&
            donor.RhFactor.HasValue &&
            (donor.BloodType.Value != effectiveAbo || donor.RhFactor.Value != effectiveRh);

        var oldStatus = bloodBag.Status;
        var oldBloodType = bloodBag.BloodType.ToString();
        var oldRhFactor = bloodBag.RhFactor.ToString();
        var confirmedGroup = BloodBagMappings.FormatBloodGroup(effectiveAbo, effectiveRh);
        var weakDNote = request.ConfirmedRhFactor == RhFactor.NEGATIVE && request.WeakDResult == TestResult.POSITIVE
            ? "Weak D dương tính -> xếp loại Rh(+)."
            : null;

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var testResult = new BloodTestResult
        {
            BagId = bloodBag.BagId,
            TechnicianId = userId,
            HivResult = request.HivResult,
            HbvResult = request.HbvResult,
            HcvResult = request.HcvResult,
            SyphilisResult = request.SyphilisResult,
            MalariaResult = malaria,
            IrregularAntibody = antibody,
            NatHiv = natHiv,
            NatHbv = natHbv,
            NatHcv = natHcv,
            ScoValue = request.ScoValue,
            IqcPassed = request.IqcPassed,
            AboForward = aboForward,
            AboReverse = aboReverse,
            WeakDResult = request.WeakDResult,
            ConfirmedBloodType = effectiveAbo,
            ConfirmedRh = effectiveRh,
            HasBloodGroupDiscrepancy = hasBloodGroupDiscrepancy,
            OverallConclusion = conclusion,
            SerumSampleLocation = string.IsNullOrWhiteSpace(request.SerumSampleLocation) ? null : request.SerumSampleLocation.Trim(),
            SampleRetentionUntil = DateOnly.FromDateTime(now).AddYears(SerumRetentionYears),
            Din = string.IsNullOrWhiteSpace(request.Din) ? bloodBag.Din : request.Din.Trim(),
            Notes = CombineNotes(weakDNote, request.Notes),
            TestedAt = now
        };

        _context.BloodTestResults.Add(testResult);

        string changeReason;
        string userMessage;

        if (conclusion == OverallConclusion.FAILED)
        {
            var failureDetails = string.Join(", ", positiveLabels);
            bloodBag.Status = BagStatus.LOCKED;
            bloodBag.IsTtiBlocked = true;
            bloodBag.BlockReasonCode = "TTI_POSITIVE";
            bloodBag.DiscardReason = $"Xét nghiệm sàng lọc dương tính: {failureDetails}";

            var donorInfo = donor != null ? $" Người hiến: {donor.FullName} (CCCD: {donor.CitizenId})." : string.Empty;
            var relocationHint = bloodBag.RequiresZoneRelocation()
                ? $" Cần chuyển vật lý sang tủ Cách ly chờ hủy."
                : string.Empty;
            changeReason = $"CẢNH BÁO AN TOÀN TRUYỀN MÁU: Túi máu {bloodBag.Barcode} có kết quả KHÔNG ĐẠT ({failureDetails}). Túi đã bị KHÓA cách ly chờ duyệt hủy.{donorInfo}";
            userMessage = $"CẢNH BÁO: Túi máu {bloodBag.Barcode} dương tính với {failureDetails}. Túi đã bị KHÓA cách ly.{relocationHint}";
        }
        else if (conclusion == OverallConclusion.INCONCLUSIVE)
        {
            var gzDetails = string.Join(", ", grayzoneLabels);
            bloodBag.Status = BagStatus.LOCKED;
            bloodBag.BlockReasonCode = "LAB_INCONCLUSIVE";
            bloodBag.DiscardReason = $"Kết quả xét nghiệm vùng xám / chưa xác định: {gzDetails}";

            changeReason = $"Túi máu {bloodBag.Barcode} có kết quả vùng xám ({gzDetails}). Túi được tạm khóa chờ kiểm tra lặp lại và Trưởng khoa xử lý.";
            userMessage = $"Túi máu {bloodBag.Barcode} có chỉ số vùng xám ({gzDetails}) và đã được tạm khóa chờ Trưởng khoa thẩm định.";
        }
        else if (hasBloodGroupDiscrepancy)
        {
            var donorPrevGroup = BloodBagMappings.FormatBloodGroup(donor!.BloodType!.Value, donor.RhFactor!.Value);
            bloodBag.Status = BagStatus.LOCKED;
            bloodBag.BlockReasonCode = "BLOOD_GROUP_DISCREPANCY";
            bloodBag.DiscardReason = $"Bất đồng nhóm máu: Kết quả Lab là {confirmedGroup}, khác nhóm máu đã khẳng định trước đó của người hiến ({donorPrevGroup}).";

            changeReason = $"CHẶN CỨNG BẤT ĐỒNG NHÓM MÁU: Túi {bloodBag.Barcode} định nhóm {confirmedGroup} khác hồ sơ đã khẳng định {donorPrevGroup} của người hiến {donor.FullName}. Túi đã bị khóa, không ghi đè hồ sơ người hiến.";
            userMessage = $"CẢNH BÁO BẤT ĐỒNG NHÓM MÁU: Kết quả {confirmedGroup} khác nhóm máu đã khẳng định trước đó ({donorPrevGroup}). Túi máu đã bị KHÓA cứng chờ kiểm tra dây túi và Trưởng khoa thẩm định.";
        }
        else
        {
            // Kết quả PASSED hợp lệ -> Giữ ở READY_TESTING chờ Trưởng khoa / KTV trưởng (LAB_APPROVE) phê duyệt (SoD)
            changeReason = $"KTV đã ghi nhận kết quả 5 TTI + 3 NAT ĐẠT chuẩn và định nhóm {confirmedGroup} cho túi {bloodBag.Barcode}. Chờ Trưởng khoa phê duyệt để chuyển Đạt xét nghiệm.";
            userMessage = $"Đã ghi nhận kết quả xét nghiệm ĐẠT chuẩn (nhóm {confirmedGroup}) cho túi {bloodBag.Barcode}. Kết quả đang chờ Trưởng khoa / KTV trưởng phê duyệt.";
        }

        var truncatedChangeReason = AuditLogHelper.TruncateSafe(changeReason);

        var auditLog = new AuditLog
        {
            TableName = "blood_bags",
            RecordId = bloodBag.BagId,
            ActionType = oldStatus != bloodBag.Status ? ActionType.STATUS_CHANGE : ActionType.UPDATE,
            OldState = JsonSerializer.Serialize(new { status = oldStatus.ToString(), bloodType = oldBloodType, rhFactor = oldRhFactor }),
            NewState = JsonSerializer.Serialize(new
            {
                status = bloodBag.Status.ToString(),
                overallConclusion = conclusion.ToString(),
                hasBloodGroupDiscrepancy,
                blockReasonCode = bloodBag.BlockReasonCode,
                discardReason = bloodBag.DiscardReason
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = truncatedChangeReason,
            CreatedAt = now
        };
        _context.AuditLogs.Add(auditLog);

        if (oldStatus != bloodBag.Status)
        {
            _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
                bloodBag.BagId,
                oldStatus,
                bloodBag.Status,
                userId,
                auditLog.LogId,
                truncatedChangeReason,
                now,
                reasonCode: bloodBag.BlockReasonCode));
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        await SendCriticalNotificationsIfNeededAsync(bloodBag, testResult, conclusion, hasBloodGroupDiscrepancy, donor);

        var technician = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId);
        testResult.Technician = technician;

        return ToDto(testResult, bloodBag, userMessage);
    }

    public async Task<LabTestResultDto> ApproveLabTestAsync(
        Guid testId,
        ApproveLabTestRequest request,
        Guid approverId,
        string? ipAddress)
    {
        if (testId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "ID kết quả xét nghiệm không hợp lệ.");
        }

        var testResult = await _context.BloodTestResults
            .Include(tr => tr.Technician)
            .Include(tr => tr.Bag)
                .ThenInclude(b => b!.ComponentType)
            .Include(tr => tr.Bag)
                .ThenInclude(b => b!.Location)
            .Include(tr => tr.Bag)
                .ThenInclude(b => b!.Session)
                    .ThenInclude(s => s!.Appointment)
                        .ThenInclude(a => a!.Donor)
            .FirstOrDefaultAsync(tr => tr.TestId == testId);

        if (testResult == null || testResult.Bag == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy kết quả xét nghiệm #{testId}.");
        }

        if (testResult.ApprovedAt.HasValue)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Kết quả xét nghiệm của túi '{testResult.Bag.Barcode}' đã được phê duyệt trước đó.");
        }

        if (testResult.TechnicianId == approverId)
        {
            throw new HttpException(
                StatusCodes.Status403Forbidden,
                "Vi phạm nguyên tắc phân tách nhiệm vụ: Người phê duyệt kết quả xét nghiệm không được trùng với Kỹ thuật viên đã nhập kết quả.");
        }

        var bloodBag = testResult.Bag;
        var now = DateTime.UtcNow;

        if (testResult.OverallConclusion == OverallConclusion.PASSED)
        {
            if (bloodBag.ExpiredAt <= now)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Túi máu '{bloodBag.Barcode}' đã hết hạn sử dụng, không thể phê duyệt chuyển sang Đạt xét nghiệm.");
            }

            if (testResult.HasBloodGroupDiscrepancy && !request.ResolveBloodGroupDiscrepancy)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    "Túi máu đang bị khóa do bất đồng nhóm máu với hồ sơ người hiến. Vui lòng xác nhận đã kiểm tra lại dây túi và nhập biên bản giải trình để phê duyệt giải quyết bất đồng.");
            }

            if (testResult.HasBloodGroupDiscrepancy && string.IsNullOrWhiteSpace(request.Notes))
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    "Bắt buộc nhập ghi chú thẩm định giải trình khi phê duyệt ca bất đồng nhóm máu.");
            }
        }

        var oldStatus = bloodBag.Status;
        var confirmedGroup = BloodBagMappings.FormatBloodGroup(testResult.ConfirmedBloodType, testResult.ConfirmedRh);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        testResult.ApprovedBy = approverId;
        testResult.ApprovedAt = now;
        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            testResult.Notes = CombineNotes(testResult.Notes, $"[Phê duyệt]: {request.Notes.Trim()}");
        }

        string userMessage;
        string changeReason;

        if (testResult.OverallConclusion == OverallConclusion.PASSED)
        {
            bloodBag.Status = BagStatus.TESTED_PASSED;
            bloodBag.BloodType = testResult.ConfirmedBloodType;
            bloodBag.RhFactor = testResult.ConfirmedRh;
            bloodBag.IsLabConfirmedBloodGroup = true;
            bloodBag.BlockReasonCode = null;
            bloodBag.DiscardReason = null;

            if (bloodBag.IsExternal)
            {
                bloodBag.IsConfirmatoryTyped = true;
                bloodBag.ConfirmatoryTypedBy = approverId;
                bloodBag.ConfirmatoryTypedAt = now;
            }

            var donor = bloodBag.Session?.Appointment?.Donor;
            if (donor != null)
            {
                donor.BloodType = testResult.ConfirmedBloodType;
                donor.RhFactor = testResult.ConfirmedRh;
                donor.IsLabConfirmedBloodGroup = true;
            }

            changeReason = testResult.HasBloodGroupDiscrepancy
                ? $"Trưởng khoa đã thẩm định giải quyết bất đồng nhóm máu và phê duyệt kết quả ĐẠT cho túi {bloodBag.Barcode} (nhóm {confirmedGroup}). Ghi chú: {request.Notes?.Trim()}"
                : $"Trưởng khoa phê duyệt kết quả xét nghiệm 5 TTI + 3 NAT ĐẠT chuẩn cho túi {bloodBag.Barcode} (nhóm khẳng định {confirmedGroup}). Túi chuyển sang Đạt xét nghiệm.";
            userMessage = $"Đã phê duyệt kết quả xét nghiệm túi {bloodBag.Barcode} (nhóm {confirmedGroup}). Túi máu đã chuyển sang trạng thái Đạt xét nghiệm.";
        }
        else
        {
            changeReason = $"Trưởng khoa xác nhận phê duyệt hồ sơ xét nghiệm {testResult.OverallConclusion} cho túi {bloodBag.Barcode}. Túi giữ nguyên trạng thái khóa cách ly chờ xử lý.";
            userMessage = $"Đã xác nhận phê duyệt hồ sơ xét nghiệm túi {bloodBag.Barcode}. Túi tiếp tục giữ trạng thái khóa cách ly.";
        }

        var truncatedReason = AuditLogHelper.TruncateSafe(changeReason);
        var auditLog = new AuditLog
        {
            TableName = "blood_test_results",
            RecordId = testResult.TestId,
            ActionType = oldStatus != bloodBag.Status ? ActionType.STATUS_CHANGE : ActionType.UPDATE,
            OldState = JsonSerializer.Serialize(new { status = oldStatus.ToString(), approvedAt = (DateTime?)null }),
            NewState = JsonSerializer.Serialize(new
            {
                status = bloodBag.Status.ToString(),
                approvedBy = approverId,
                approvedAt = now,
                confirmedBloodGroup = confirmedGroup,
                resolvedDiscrepancy = request.ResolveBloodGroupDiscrepancy
            }),
            PerformedBy = approverId,
            IpAddress = ipAddress,
            ChangeReason = truncatedReason,
            CreatedAt = now
        };
        _context.AuditLogs.Add(auditLog);

        if (oldStatus != bloodBag.Status)
        {
            _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
                bloodBag.BagId,
                oldStatus,
                bloodBag.Status,
                approverId,
                auditLog.LogId,
                truncatedReason,
                now,
                reasonCode: "LAB_APPROVED"));
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        var approver = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == approverId);
        testResult.ApprovedByUser = approver;

        return ToDto(testResult, bloodBag, userMessage);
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
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .Include(b => b.Session)
                .ThenInclude(s => s!.Appointment)
                    .ThenInclude(a => a!.Donor)
            .Include(b => b.TestResults)
                .ThenInclude(tr => tr.Technician)
            .Include(b => b.TestResults)
                .ThenInclude(tr => tr.ApprovedByUser)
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

        return ToDto(testResult, bloodBag, $"Kết quả xét nghiệm túi máu {bloodBag.Barcode}.");
    }

    private static void ValidatePagingAndSource(LabTestQueueFilterDto filter)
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
    }

    private static void ValidateRecordRequest(RecordLabTestRequest request)
    {
        if (!request.IqcPassed)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Nội kiểm chất lượng (IQC) của mẻ chạy xét nghiệm chưa đạt. Không được phép ghi nhận kết quả.");
        }

        if (!request.MalariaResult.HasValue)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Kết quả xét nghiệm Sốt rét (tác nhân thứ 5) là bắt buộc.");
        }

        if (!request.IrregularAntibody.HasValue)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Kết quả sàng lọc kháng thể bất thường là bắt buộc.");
        }

        if (!request.NatHiv.HasValue || !request.NatHbv.HasValue || !request.NatHcv.HasValue)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Bắt buộc nhập đủ 3 chỉ số xét nghiệm NAT (NAT-HIV, NAT-HBV, NAT-HCV).");
        }

        if (!request.AboForward.HasValue || !request.AboReverse.HasValue)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Bắt buộc nhập đủ kết quả định nhóm ABO bằng cả 2 phương pháp (Huyết thanh mẫu và Hồng cầu mẫu).");
        }

        if (request.AboForward.Value != request.AboReverse.Value)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Bất đồng định nhóm ABO 2 phương pháp: Huyết thanh mẫu ({request.AboForward.Value}) khác Hồng cầu mẫu ({request.AboReverse.Value}). Vui lòng kiểm tra lại mẫu trước khi ghi nhận.");
        }

        if (request.ConfirmedBloodType != request.AboForward.Value)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Nhóm máu ABO khẳng định phải khớp với kết quả định nhóm 2 phương pháp.");
        }

        if (request.ConfirmedRhFactor == RhFactor.NEGATIVE && !request.WeakDResult.HasValue)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Khi định nhóm Rh ban đầu là Âm tính (-), bắt buộc phải thực hiện và nhập kết quả xét nghiệm Weak D.");
        }
    }

    private static (OverallConclusion Conclusion, List<string> Positives, List<string> Grayzones) EvaluateScreeningConclusion(
        TestResult hiv,
        TestResult hbv,
        TestResult hcv,
        TestResult syphilis,
        TestResult malaria,
        TestResult antibody,
        TestResult natHiv,
        TestResult natHbv,
        TestResult natHcv,
        TestResult? weakD)
    {
        var indicators = new (string Label, TestResult Value)[]
        {
            ("HIV", hiv),
            ("HBV (HBsAg)", hbv),
            ("HCV", hcv),
            ("Giang mai", syphilis),
            ("Sốt rét", malaria),
            ("Kháng thể bất thường", antibody),
            ("NAT-HIV", natHiv),
            ("NAT-HBV", natHbv),
            ("NAT-HCV", natHcv),
        };

        var positives = indicators.Where(x => x.Value == TestResult.POSITIVE).Select(x => x.Label).ToList();
        if (positives.Count > 0)
        {
            return (OverallConclusion.FAILED, positives, new List<string>());
        }

        var grayzones = indicators.Where(x => x.Value == TestResult.GRAYZONE).Select(x => x.Label).ToList();
        if (weakD == TestResult.GRAYZONE)
        {
            grayzones.Add("Weak D");
        }

        if (grayzones.Count > 0)
        {
            return (OverallConclusion.INCONCLUSIVE, positives, grayzones);
        }

        return (OverallConclusion.PASSED, positives, grayzones);
    }

    private async Task SendCriticalNotificationsIfNeededAsync(
        BloodBag bloodBag,
        BloodTestResult testResult,
        OverallConclusion conclusion,
        bool hasBloodGroupDiscrepancy,
        Donor? donor)
    {
        if (_notificationService == null) return;

        try
        {
            if (conclusion == OverallConclusion.FAILED)
            {
                var locationText = bloodBag.Location != null
                    ? $"{bloodBag.Location.RefrigeratorName} - {bloodBag.Location.ShelfNumber}"
                    : "Chưa gán vị trí tủ";

                await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: $"[KHẨN TTI+] Túi máu {bloodBag.Barcode} dương tính - Cần cách ly ngay",
                    Content: $"Túi máu {bloodBag.Barcode} có kết quả xét nghiệm KHÔNG ĐẠT ({bloodBag.DiscardReason}). Vị trí hiện tại: {locationText}. Túi đã bị khóa trên hệ thống; đề nghị rút vật lý sang tủ cách ly chờ hủy ngay lập tức.",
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
            else if (hasBloodGroupDiscrepancy)
            {
                var confirmedGroup = BloodBagMappings.FormatBloodGroup(testResult.ConfirmedBloodType, testResult.ConfirmedRh);
                var prevGroup = donor != null && donor.BloodType.HasValue && donor.RhFactor.HasValue
                    ? BloodBagMappings.FormatBloodGroup(donor.BloodType.Value, donor.RhFactor.Value)
                    : "không rõ";

                await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: $"[KHẨN] Bất đồng nhóm máu túi {bloodBag.Barcode}",
                    Content: $"Túi máu {bloodBag.Barcode} có kết quả định nhóm {confirmedGroup}, bất đồng với nhóm máu đã khẳng định trước đó ({prevGroup}) của người hiến {donor?.FullName}. Túi đã bị khóa cứng chờ Trưởng khoa kiểm tra lại dây túi và thẩm định.",
                    NotificationType: "LAB_BLOOD_GROUP_DISCREPANCY",
                    SourceModule: "Inventory",
                    RoleCodes: new[] { "BB_HEAD" },
                    PermissionCode: "LAB_APPROVE",
                    SourceEventId: testResult.TestId,
                    DeduplicationKeyPrefix: $"lab-blood-discrepancy:{bloodBag.BagId}:{testResult.TestId}",
                    ResourceType: "BLOOD_BAG",
                    ResourceId: bloodBag.BagId,
                    ActionPath: "/inventory/lab-tests",
                    Priority: NotificationPriority.Critical,
                    EnqueueEmail: true,
                    EmailCategoryLabel: "Cảnh báo bất đồng nhóm máu",
                    EmailCtaLabel: "Mở hàng chờ phê duyệt xét nghiệm",
                    RequiresAck: true));
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Không thể gửi thông báo cảnh báo xét nghiệm cho túi máu {Barcode}.", bloodBag.Barcode);
        }
    }

    private static string? CombineNotes(string? a, string? b)
    {
        var parts = new[] { a?.Trim(), b?.Trim() }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        return parts.Count == 0 ? null : AuditLogHelper.TruncateSafe(string.Join(" | ", parts), 500);
    }

    private static LabTestResultDto ToDto(BloodTestResult tr, BloodBag bag, string message)
    {
        var donor = bag.Session?.Appointment?.Donor;
        string? donorConfirmedGroup = donor != null && donor.IsLabConfirmedBloodGroup && donor.BloodType.HasValue && donor.RhFactor.HasValue
            ? BloodBagMappings.FormatBloodGroup(donor.BloodType.Value, donor.RhFactor.Value)
            : null;

        return new LabTestResultDto
        {
            TestId = tr.TestId,
            BagId = bag.BagId,
            Barcode = bag.Barcode,
            HivResult = tr.HivResult.ToString(),
            HbvResult = tr.HbvResult.ToString(),
            HcvResult = tr.HcvResult.ToString(),
            SyphilisResult = tr.SyphilisResult.ToString(),
            MalariaResult = tr.MalariaResult?.ToString(),
            IrregularAntibody = tr.IrregularAntibody.ToString(),
            NatHiv = tr.NatHiv?.ToString(),
            NatHbv = tr.NatHbv?.ToString(),
            NatHcv = tr.NatHcv?.ToString(),
            ScoValue = tr.ScoValue,
            IqcPassed = tr.IqcPassed,
            AboForward = tr.AboForward?.ToString(),
            AboReverse = tr.AboReverse?.ToString(),
            WeakDResult = tr.WeakDResult?.ToString(),
            ConfirmedBloodType = tr.ConfirmedBloodType.ToString(),
            ConfirmedRhFactor = tr.ConfirmedRh.ToString(),
            ConfirmedBloodGroup = BloodBagMappings.FormatBloodGroup(tr.ConfirmedBloodType, tr.ConfirmedRh),
            HasBloodGroupDiscrepancy = tr.HasBloodGroupDiscrepancy,
            OverallConclusion = tr.OverallConclusion.ToString(),
            NewBagStatus = bag.Status.ToString(),
            DiscardReason = bag.DiscardReason,
            LocationZone = bag.Location?.Zone,
            RequiresZoneRelocation = bag.RequiresZoneRelocation(),
            SerumSampleLocation = tr.SerumSampleLocation,
            SampleRetentionUntil = tr.SampleRetentionUntil,
            Din = tr.Din,
            Notes = tr.Notes,
            TechnicianId = tr.TechnicianId,
            TechnicianName = tr.Technician?.FullName ?? $"KTV #{tr.TechnicianId}",
            TestedAt = tr.TestedAt,
            IsApproved = tr.ApprovedAt.HasValue,
            ApprovedBy = tr.ApprovedBy,
            ApprovedByName = tr.ApprovedByUser?.FullName,
            ApprovedAt = tr.ApprovedAt,
            DonorName = donor?.FullName,
            DonorConfirmedBloodGroup = donorConfirmedGroup,
            ComponentTypeName = bag.ComponentType?.TypeName,
            VolumeMl = bag.VolumeMl,
            Message = message
        };
    }
}
