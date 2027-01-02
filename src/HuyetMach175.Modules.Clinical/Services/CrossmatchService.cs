using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Clinical.DTOs.Common;
using HuyetMach175.Modules.Clinical.DTOs.Crossmatch;
using HuyetMach175.Modules.Clinical.Mappings;
using HuyetMach175.Modules.Clinical.Processing;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using HuyetMach175.SharedKernel.Notifications;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HuyetMach175.Modules.Clinical.Services;

public class CrossmatchService : ICrossmatchService
{
    public const int RecentTransfusionSampleValidityHours = 72;
    public const int SampleAndSegmentRetentionDays = 7;

    private readonly ApplicationDbContext _context;
    private readonly INotificationIngestionService? _notificationService;
    private readonly ILogger<CrossmatchService>? _logger;

    public CrossmatchService(
        ApplicationDbContext context,
        INotificationIngestionService? notificationService = null,
        ILogger<CrossmatchService>? logger = null)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
    }

    public static bool IsSampleExpired(PatientBloodSample sample, DateTime nowUtc)
    {
        if (sample.Condition == PatientSampleCondition.EXPIRED)
        {
            return true;
        }

        if (sample.ExpiresAt.HasValue && sample.ExpiresAt.Value <= nowUtc)
        {
            return true;
        }

        return sample.RetentionUntil <= nowUtc;
    }

    public static (bool CanDispatch, string? BlockReason) EvaluateAllocationDispatchReadiness(
        IssuanceMode issuanceMode,
        CrossmatchTest? latestCrossmatch)
    {
        if (issuanceMode == IssuanceMode.EMERGENCY_BYPASS)
        {
            return (true, null);
        }

        if (latestCrossmatch == null)
        {
            return issuanceMode == IssuanceMode.URGENT_PENDING_AHG
                ? (false, "Chưa có kết quả phản ứng chéo pha nước muối 22°C.")
                : (false, "Chưa có kết quả phản ứng chéo 3 môi trường.");
        }

        if (latestCrossmatch.OverallResult == CrossmatchOverallResult.INCOMPATIBLE)
        {
            return (false, "Phản ứng chéo KHÔNG HÒA HỢP - cấm xuất kho túi máu này.");
        }

        if (issuanceMode == IssuanceMode.URGENT_PENDING_AHG)
        {
            return latestCrossmatch.OverallResult is CrossmatchOverallResult.COMPATIBLE or CrossmatchOverallResult.PARTIAL_22C_COMPATIBLE
                ? (true, null)
                : (false, "Cần hoàn tất tối thiểu pha nước muối 22°C hòa hợp trước khi xuất kho khẩn cấp.");
        }

        return latestCrossmatch.OverallResult == CrossmatchOverallResult.COMPATIBLE
            ? (true, null)
            : (false, "Phiếu thường quy bắt buộc hoàn tất phản ứng chéo đủ 3 môi trường (22°C, 37°C, AHG) và ống tự chứng đạt hòa hợp.");
    }

    public static string FormatSampleConditionText(PatientSampleCondition condition) => condition switch
    {
        PatientSampleCondition.ACCEPTABLE => "Đạt tiêu chuẩn",
        PatientSampleCondition.HEMOLYZED => "Vỡ hồng cầu / tán huyết",
        PatientSampleCondition.CLOTTED => "Mẫu bị đông máu",
        PatientSampleCondition.INSUFFICIENT_VOLUME => "Thiếu thể tích mẫu",
        PatientSampleCondition.UNLABELED_OR_MISMATCHED => "Thiếu nhãn / sai định danh bệnh nhân",
        PatientSampleCondition.EXPIRED => "Quá hạn hiệu lực 72 giờ",
        _ => condition.ToString()
    };

    public static string FormatAntibodyScreenText(TestResult result) => result switch
    {
        TestResult.NEGATIVE => "Âm tính",
        TestResult.POSITIVE => "Dương tính",
        TestResult.GRAYZONE => "Nghi ngờ / Vùng xám",
        _ => result.ToString()
    };

    public static string FormatCrossmatchOverallText(CrossmatchOverallResult result) => result switch
    {
        CrossmatchOverallResult.PENDING => "Chờ hoàn tất hòa hợp",
        CrossmatchOverallResult.PARTIAL_22C_COMPATIBLE => "Đạt pha 22°C (chờ 37°C & AHG)",
        CrossmatchOverallResult.COMPATIBLE => "Hòa hợp đầy đủ (3 môi trường)",
        CrossmatchOverallResult.INCOMPATIBLE => "Không hòa hợp",
        _ => result.ToString()
    };

    public async Task<PagedResult<CrossmatchQueueItemDto>> GetQueueAsync(CrossmatchQueueFilterDto filter)
    {
        BloodRequestProcessing.ValidatePagination(filter.PageNumber, filter.PageSize);

        var mode = filter.Mode?.Trim().ToLowerInvariant() ?? "active";
        var nowUtc = DateTime.UtcNow;

        var query = _context.BloodRequests
            .AsNoTracking()
            .Include(r => r.Doctor)
                .ThenInclude(d => d!.Department)
            .Include(r => r.Patient)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.Crossmatch)
            .Include(r => r.PatientBloodSamples)
            .Where(r => r.Status != RequestStatus.DRAFT && r.Status != RequestStatus.REJECTED);

        if (mode == "active")
        {
            query = query.Where(r => r.Status == RequestStatus.PENDING || r.Status == RequestStatus.READY);
        }
        else if (mode == "retrospective")
        {
            query = query.Where(r =>
                (r.IssuanceMode == IssuanceMode.URGENT_PENDING_AHG || r.IssuanceMode == IssuanceMode.EMERGENCY_BYPASS) &&
                r.Allocations.Any(a =>
                    (a.Status == AllocationStatus.RESERVED || a.Status == AllocationStatus.ISSUED || a.Status == AllocationStatus.COMPLETED) &&
                    (a.Crossmatch == null ||
                     a.Crossmatch.OverallResult == CrossmatchOverallResult.PENDING ||
                     a.Crossmatch.OverallResult == CrossmatchOverallResult.PARTIAL_22C_COMPATIBLE)));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(r =>
                EF.Functions.ILike(r.RequestCode, $"%{kw}%") ||
                EF.Functions.ILike(r.PatientCode, $"%{kw}%") ||
                EF.Functions.ILike(r.PatientName, $"%{kw}%"));
        }

        var totalCount = await query.CountAsync();

        var requests = await query
            .OrderBy(r => r.UrgencyLevel == UrgencyLevel.EMERGENCY ? 0 : r.UrgencyLevel == UrgencyLevel.URGENT ? 1 : 2)
            .ThenByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.RequestId)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var requestIds = requests.Select(r => r.RequestId).ToList();
        var patientIds = requests
            .Where(r => r.PatientId.HasValue)
            .Select(r => r.PatientId!.Value)
            .Distinct()
            .ToList();

        var patientRecentSamples = patientIds.Count == 0
            ? new List<PatientBloodSample>()
            : await _context.PatientBloodSamples
                .AsNoTracking()
                .Where(s => patientIds.Contains(s.PatientId) && s.RetentionUntil > nowUtc)
                .OrderByDescending(s => s.ReceivedAt)
                .ToListAsync();

        var immunoTests = requestIds.Count == 0 && patientIds.Count == 0
            ? new List<PatientImmunohematologyTest>()
            : await _context.PatientImmunohematologyTests
                .AsNoTracking()
                .Where(t =>
                    (t.RequestId.HasValue && requestIds.Contains(t.RequestId.Value)) ||
                    patientIds.Contains(t.PatientId))
                .OrderByDescending(t => t.PerformedAt)
                .ToListAsync();

        var items = requests.Select(r =>
        {
            var candidateSamples = r.PatientBloodSamples
                .Concat(r.PatientId.HasValue
                    ? patientRecentSamples.Where(s => s.PatientId == r.PatientId.Value)
                    : Enumerable.Empty<PatientBloodSample>())
                .DistinctBy(s => s.SampleId)
                .OrderByDescending(s => s.ReceivedAt)
                .ToList();

            var validSample = candidateSamples.FirstOrDefault(s => s.IsAcceptable && !IsSampleExpired(s, nowUtc));
            var latestSample = validSample ?? candidateSamples.FirstOrDefault();

            var latestImmuno = immunoTests.FirstOrDefault(t => t.RequestId == r.RequestId)
                ?? (r.PatientId.HasValue ? immunoTests.FirstOrDefault(t => t.PatientId == r.PatientId.Value) : null);

            var activeAllocations = r.Allocations
                .Where(a => a.Status is AllocationStatus.RESERVED or AllocationStatus.ISSUED or AllocationStatus.COMPLETED)
                .ToList();

            var compatibleCount = activeAllocations.Count(a => a.Crossmatch?.OverallResult == CrossmatchOverallResult.COMPATIBLE);
            var partialCount = activeAllocations.Count(a => a.Crossmatch?.OverallResult == CrossmatchOverallResult.PARTIAL_22C_COMPATIBLE);
            var incompatibleCount = activeAllocations.Count(a => a.Crossmatch?.OverallResult == CrossmatchOverallResult.INCOMPATIBLE);
            var pendingCount = activeAllocations.Count - compatibleCount - partialCount - incompatibleCount;

            var needsRetro = (r.IssuanceMode is IssuanceMode.URGENT_PENDING_AHG or IssuanceMode.EMERGENCY_BYPASS) &&
                             activeAllocations.Any(a =>
                                 a.Crossmatch == null ||
                                 a.Crossmatch.OverallResult is CrossmatchOverallResult.PENDING or CrossmatchOverallResult.PARTIAL_22C_COMPATIBLE);

            return new CrossmatchQueueItemDto
            {
                RequestId = r.RequestId,
                RequestCode = r.RequestCode,
                PatientId = r.PatientId,
                PatientCode = r.PatientCode,
                PatientName = r.PatientName,
                PatientGender = r.PatientGender,
                PatientDateOfBirth = r.PatientDateOfBirth,
                PatientBloodGroupDisplay = BloodCompatibilityRules.FormatBloodGroup(r.PatientBloodType, r.PatientRh),
                DepartmentName = r.Doctor?.Department?.DepartmentName,
                DoctorName = r.Doctor?.FullName,
                UrgencyLevel = r.UrgencyLevel,
                IssuanceMode = r.IssuanceMode,
                IssuanceModeText = BloodRequestMappings.FormatIssuanceModeText(r.IssuanceMode),
                RequestStatus = r.Status,
                HasRecentTransfusionOrPregnancy = r.HasRecentTransfusionOrPregnancy,
                CreatedAt = r.CreatedAt,
                HasValidSample = validSample != null,
                ActiveSampleCode = latestSample?.SampleCode,
                ActiveSampleExpiresAt = latestSample?.ExpiresAt,
                IsSampleExpired = latestSample != null && IsSampleExpired(latestSample, nowUtc),
                HasImmunohematologyTest = latestImmuno != null,
                ConfirmedBloodGroup = latestImmuno != null
                    ? BloodCompatibilityRules.FormatBloodGroup(latestImmuno.ConfirmedBloodType, latestImmuno.ConfirmedRh)
                    : null,
                AntibodyScreenResult = latestImmuno?.AntibodyScreenResult,
                HasUnresolvedDiscrepancy = latestImmuno != null &&
                                           latestImmuno.HasHistoricalDiscrepancy &&
                                           !latestImmuno.IsHistoricalDiscrepancyResolved,
                TotalAllocatedBags = activeAllocations.Count,
                CompatibleBagsCount = compatibleCount,
                Partial22CBagsCount = partialCount,
                IncompatibleBagsCount = incompatibleCount,
                PendingCrossmatchBagsCount = pendingCount,
                NeedsRetrospectiveFollowup = needsRetro
            };
        }).ToList();

        return new PagedResult<CrossmatchQueueItemDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<CrossmatchWorkspaceDto> GetWorkspaceAsync(Guid requestId)
    {
        if (requestId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu yêu cầu máu không hợp lệ.");
        }

        var nowUtc = DateTime.UtcNow;

        var request = await _context.BloodRequests
            .AsNoTracking()
            .Include(r => r.Doctor)
                .ThenInclude(d => d!.Department)
            .Include(r => r.Patient)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.Bag)
                    .ThenInclude(b => b!.ComponentType)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.Crossmatch)
                    .ThenInclude(c => c!.Sample)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.Crossmatch)
                    .ThenInclude(c => c!.PerformedByUser)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.Crossmatch)
                    .ThenInclude(c => c!.UpdatedByUser)
            .FirstOrDefaultAsync(r => r.RequestId == requestId);

        if (request == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu yêu cầu máu với mã #{requestId}.");
        }

        var patient = request.Patient;
        if (patient == null)
        {
            patient = await _context.Patients
                .AsNoTracking()
                .FirstOrDefaultAsync(p => EF.Functions.ILike(p.PatientCode, request.PatientCode));
        }

        var patientId = patient?.PatientId ?? request.PatientId;

        var samples = await _context.PatientBloodSamples
            .AsNoTracking()
            .Include(s => s.ReceivedByUser)
            .Where(s =>
                s.RequestId == request.RequestId ||
                (patientId.HasValue && s.PatientId == patientId.Value && s.RetentionUntil > nowUtc))
            .OrderByDescending(s => s.ReceivedAt)
            .ToListAsync();

        var immunoTests = await _context.PatientImmunohematologyTests
            .AsNoTracking()
            .Include(t => t.Sample)
            .Include(t => t.PerformedByUser)
            .Where(t =>
                t.RequestId == request.RequestId ||
                (patientId.HasValue && t.PatientId == patientId.Value))
            .OrderByDescending(t => t.PerformedAt)
            .Take(10)
            .ToListAsync();

        var activeAllocations = request.Allocations
            .Where(a => a.Status is AllocationStatus.RESERVED or AllocationStatus.ISSUED or AllocationStatus.COMPLETED)
            .OrderBy(a => a.ReservedAt)
            .Select(a =>
            {
                var (canDispatch, blockReason) = EvaluateAllocationDispatchReadiness(request.IssuanceMode, a.Crossmatch);
                return new CrossmatchAllocationItemDto
                {
                    AllocationId = a.AllocationId,
                    BagId = a.BagId,
                    Barcode = a.Bag?.Barcode ?? string.Empty,
                    BagBloodGroup = a.Bag != null
                        ? BloodCompatibilityRules.FormatBloodGroup(a.Bag.BloodType, a.Bag.RhFactor)
                        : string.Empty,
                    ComponentName = a.Bag?.ComponentType?.TypeName ?? string.Empty,
                    VolumeMl = a.Bag?.VolumeMl ?? 0,
                    BagExpiredAt = a.Bag?.ExpiredAt,
                    AllocationStatus = a.Status,
                    BagStatus = a.Bag?.Status,
                    ReservedAt = a.ReservedAt,
                    IssuedAt = a.IssuedAt,
                    LatestCrossmatch = a.Crossmatch != null ? ToCrossmatchDto(a.Crossmatch, a.Bag) : null,
                    CanDispatchNow = canDispatch,
                    DispatchBlockReason = blockReason
                };
            })
            .ToList();

        string? historicalGroup = patient?.ConfirmedBloodType.HasValue == true && patient.ConfirmedRh.HasValue
            ? BloodCompatibilityRules.FormatBloodGroup(patient.ConfirmedBloodType.Value, patient.ConfirmedRh.Value)
            : null;

        return new CrossmatchWorkspaceDto
        {
            RequestId = request.RequestId,
            RequestCode = request.RequestCode,
            PatientId = patientId,
            PatientCode = request.PatientCode,
            PatientName = request.PatientName,
            PatientGender = request.PatientGender ?? patient?.Gender,
            PatientDateOfBirth = request.PatientDateOfBirth ?? patient?.DateOfBirth,
            PatientBloodType = request.PatientBloodType,
            PatientRh = request.PatientRh,
            PatientBloodGroupDisplay = BloodCompatibilityRules.FormatBloodGroup(request.PatientBloodType, request.PatientRh),
            PatientHistoricalBloodGroup = historicalGroup,
            PatientHasIrregularAntibody = patient?.HasIrregularAntibody ?? false,
            PatientHistoryNotes = patient?.HistoryNotes,
            DepartmentName = request.Doctor?.Department?.DepartmentName,
            DoctorName = request.Doctor?.FullName,
            UrgencyLevel = request.UrgencyLevel,
            IssuanceMode = request.IssuanceMode,
            IssuanceModeText = BloodRequestMappings.FormatIssuanceModeText(request.IssuanceMode),
            RequestStatus = request.Status,
            HasRecentTransfusionOrPregnancy = request.HasRecentTransfusionOrPregnancy,
            PhysicianEmergencyApproval = request.PhysicianEmergencyApproval,
            Diagnosis = request.Diagnosis,
            CreatedAt = request.CreatedAt,
            Samples = samples.Select(s => ToSampleDto(s, nowUtc)).ToList(),
            ImmunohematologyTests = immunoTests.Select(ToImmunoDto).ToList(),
            Allocations = activeAllocations
        };
    }

    public async Task<PatientBloodSampleDto> ReceiveSampleAsync(CreatePatientSampleRequest request, Guid userId, string? ipAddress)
    {
        var actor = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin kỹ thuật viên xét nghiệm không hợp lệ.");

        if (request.RequestId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu yêu cầu máu không hợp lệ.");
        }

        var nowUtc = DateTime.UtcNow;
        var collectedAtUtc = request.CollectedAt.Kind == DateTimeKind.Utc
            ? request.CollectedAt
            : request.CollectedAt.ToUniversalTime();

        if (collectedAtUtc > nowUtc.AddMinutes(5))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Thời điểm lấy mẫu máu bệnh nhân không được lớn hơn thời điểm hiện tại.");
        }

        if (collectedAtUtc < nowUtc.AddDays(-SampleAndSegmentRetentionDays))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Ống mẫu máu lấy cách đây quá {SampleAndSegmentRetentionDays} ngày không thể tiếp nhận để xét nghiệm hòa hợp.");
        }

        var rejectionNotes = string.IsNullOrWhiteSpace(request.RejectionNotes) ? null : request.RejectionNotes.Trim();
        var storageNote = string.IsNullOrWhiteSpace(request.StorageLocationNote) ? null : request.StorageLocationNote.Trim();
        var isAcceptable = request.Condition == PatientSampleCondition.ACCEPTABLE;

        if (!isAcceptable && string.IsNullOrWhiteSpace(rejectionNotes))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vui lòng nhập lý do từ chối ống mẫu máu không đạt tiêu chuẩn.");
        }

        return await PostgresExceptionHelper.ExecuteWithUniqueRetryAsync(
            _context,
            async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                var bloodRequest = await _context.BloodRequests
                    .Include(r => r.Patient)
                    .FirstOrDefaultAsync(r => r.RequestId == request.RequestId);

                if (bloodRequest == null)
                {
                    throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu yêu cầu máu với mã #{request.RequestId}.");
                }

                var patient = await EnsurePatientForRequestAsync(bloodRequest, nowUtc);
                var hasRecent = request.HasRecentTransfusionOrPregnancy ?? bloodRequest.HasRecentTransfusionOrPregnancy;
                DateTime? expiresAt = hasRecent ? collectedAtUtc.AddHours(RecentTransfusionSampleValidityHours) : null;
                var retentionUntil = collectedAtUtc.AddDays(SampleAndSegmentRetentionDays);

                if (isAcceptable && expiresAt.HasValue && expiresAt.Value <= nowUtc)
                {
                    throw new HttpException(
                        StatusCodes.Status400BadRequest,
                        $"Mẫu máu này đã quá hạn hiệu lực {RecentTransfusionSampleValidityHours} giờ (bệnh nhân có tiền sử truyền máu/mang thai trong 3 tháng gần đây). Vui lòng từ chối mẫu và yêu cầu khoa lâm sàng lấy ống mẫu mới.");
                }

                var sampleCode = await GenerateSampleCodeAsync(nowUtc);

                var sample = new PatientBloodSample
                {
                    SampleCode = sampleCode,
                    PatientId = patient.PatientId,
                    RequestId = bloodRequest.RequestId,
                    CollectedAt = collectedAtUtc,
                    ReceivedAt = nowUtc,
                    ReceivedBy = userId,
                    HasRecentTransfusionOrPregnancy = hasRecent,
                    ExpiresAt = expiresAt,
                    RetentionUntil = retentionUntil,
                    Condition = request.Condition,
                    IsAcceptable = isAcceptable,
                    RejectionNotes = rejectionNotes,
                    StorageLocationNote = storageNote
                };

                _context.PatientBloodSamples.Add(sample);
                await _context.SaveChangesAsync();

                _context.AuditLogs.Add(new AuditLog
                {
                    TableName = "patient_blood_samples",
                    RecordId = sample.SampleId,
                    ActionType = ActionType.INSERT,
                    OldState = null,
                    NewState = JsonSerializer.Serialize(new
                    {
                        sample.SampleId,
                        sample.SampleCode,
                        sample.PatientId,
                        sample.RequestId,
                        sample.CollectedAt,
                        sample.ExpiresAt,
                        sample.RetentionUntil,
                        condition = sample.Condition.ToString(),
                        sample.IsAcceptable,
                        sample.RejectionNotes,
                        sample.StorageLocationNote
                    }),
                    PerformedBy = userId,
                    IpAddress = ipAddress,
                    ChangeReason = isAcceptable
                        ? $"Tiếp nhận mẫu máu bệnh nhân {sample.SampleCode} cho phiếu {bloodRequest.RequestCode} ({bloodRequest.PatientName})."
                        : $"Từ chối mẫu máu bệnh nhân {sample.SampleCode} cho phiếu {bloodRequest.RequestCode} (Tình trạng: {FormatSampleConditionText(sample.Condition)}).",
                    CreatedAt = nowUtc
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                sample.ReceivedByUser = actor;
                return ToSampleDto(sample, nowUtc);
            },
            "Không thể sinh mã ống mẫu máu do có nhiều yêu cầu đồng thời. Vui lòng thử lại.");
    }

    public async Task<PatientImmunohematologyTestDto> RecordImmunohematologyTestAsync(
        RecordImmunohematologyTestRequest request,
        Guid userId,
        string? ipAddress)
    {
        var actor = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin kỹ thuật viên xét nghiệm không hợp lệ.");

        if (request.AboForward != request.AboReverse)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Kết quả định nhóm ABO 2 phương pháp không khớp (Hồng cầu mẫu: {request.AboForward}, Huyết thanh mẫu: {request.AboReverse}). Hệ thống chặn lưu — vui lòng kiểm tra lại mẫu máu và thuốc thử.");
        }

        var antibodyDetails = string.IsNullOrWhiteSpace(request.AntibodyDetails) ? null : request.AntibodyDetails.Trim();
        if (request.AntibodyScreenResult != TestResult.NEGATIVE && string.IsNullOrWhiteSpace(antibodyDetails))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vui lòng nhập chi tiết kháng thể bất thường khi kết quả dương tính hoặc nghi ngờ.");
        }

        var discrepancyNotes = string.IsNullOrWhiteSpace(request.DiscrepancyNotes) ? null : request.DiscrepancyNotes.Trim();
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        var nowUtc = DateTime.UtcNow;

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var bloodRequest = await _context.BloodRequests
            .Include(r => r.Doctor)
            .Include(r => r.Patient)
            .FirstOrDefaultAsync(r => r.RequestId == request.RequestId);

        if (bloodRequest == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu yêu cầu máu với mã #{request.RequestId}.");
        }

        var sample = await _context.PatientBloodSamples
            .Include(s => s.Patient)
            .FirstOrDefaultAsync(s => s.SampleId == request.SampleId);

        if (sample == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy ống mẫu máu bệnh nhân với mã #{request.SampleId}.");
        }

        var patient = await EnsurePatientForRequestAsync(bloodRequest, nowUtc);
        if (sample.PatientId != patient.PatientId)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Ống mẫu máu không thuộc về bệnh nhân trên phiếu yêu cầu này.");
        }

        if (!sample.IsAcceptable)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Ống mẫu {sample.SampleCode} đã bị từ chối ({FormatSampleConditionText(sample.Condition)}), không thể dùng để định nhóm.");
        }

        if (IsSampleExpired(sample, nowUtc))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Ống mẫu {sample.SampleCode} đã quá hạn hiệu lực, vui lòng yêu cầu khoa lâm sàng lấy ống mẫu mới.");
        }

        var hasHistoricalBloodGroup = patient.ConfirmedBloodType.HasValue && patient.ConfirmedRh.HasValue;
        var hasDiscrepancy = hasHistoricalBloodGroup &&
                             (patient.ConfirmedBloodType!.Value != request.AboForward ||
                              patient.ConfirmedRh!.Value != request.ConfirmedRh);

        var isResolved = false;
        if (hasDiscrepancy)
        {
            if (request.ResolveHistoricalDiscrepancy)
            {
                if (string.IsNullOrWhiteSpace(discrepancyNotes) || discrepancyNotes.Length < 5)
                {
                    throw new HttpException(StatusCodes.Status400BadRequest, "Bắt buộc nhập biên bản xác minh xử lý bất đồng nhóm máu (tối thiểu 5 ký tự).");
                }
                isResolved = true;
            }
        }

        var previousGroupLabel = hasHistoricalBloodGroup
            ? BloodCompatibilityRules.FormatBloodGroup(patient.ConfirmedBloodType!.Value, patient.ConfirmedRh!.Value)
            : null;
        var newGroupLabel = BloodCompatibilityRules.FormatBloodGroup(request.AboForward, request.ConfirmedRh);

        var test = new PatientImmunohematologyTest
        {
            SampleId = sample.SampleId,
            PatientId = patient.PatientId,
            RequestId = bloodRequest.RequestId,
            AboForward = request.AboForward,
            AboReverse = request.AboReverse,
            ConfirmedBloodType = request.AboForward,
            ConfirmedRh = request.ConfirmedRh,
            AntibodyScreenResult = request.AntibodyScreenResult,
            AntibodyDetails = antibodyDetails,
            HasHistoricalDiscrepancy = hasDiscrepancy,
            DiscrepancyNotes = discrepancyNotes,
            IsHistoricalDiscrepancyResolved = isResolved,
            PerformedBy = userId,
            PerformedAt = nowUtc,
            Notes = notes
        };

        _context.PatientImmunohematologyTests.Add(test);

        // Chỉ cập nhật hồ sơ bệnh nhân khi không có bất đồng hoặc đã xác minh xử lý bất đồng
        if (!hasDiscrepancy || isResolved)
        {
            patient.ConfirmedBloodType = request.AboForward;
            patient.ConfirmedRh = request.ConfirmedRh;
            if (request.AntibodyScreenResult == TestResult.POSITIVE)
            {
                patient.HasIrregularAntibody = true;
            }
            patient.UpdatedAt = nowUtc;

            // Bổ sung ngược nhóm máu cho phiếu tối khẩn ban đầu chưa rõ nhóm máu
            if (!bloodRequest.PatientBloodType.HasValue || !bloodRequest.PatientRh.HasValue)
            {
                bloodRequest.PatientBloodType = request.AboForward;
                bloodRequest.PatientRh = request.ConfirmedRh;
            }
        }

        await _context.SaveChangesAsync();

        _context.AuditLogs.Add(new AuditLog
        {
            TableName = "patient_immunohematology_tests",
            RecordId = test.TestId,
            ActionType = ActionType.INSERT,
            OldState = JsonSerializer.Serialize(new
            {
                patientHistoricalBloodGroup = previousGroupLabel,
                requestBloodGroup = BloodCompatibilityRules.FormatBloodGroup(bloodRequest.PatientBloodType, bloodRequest.PatientRh)
            }),
            NewState = JsonSerializer.Serialize(new
            {
                test.TestId,
                sample.SampleCode,
                confirmedBloodGroup = newGroupLabel,
                antibodyScreenResult = test.AntibodyScreenResult.ToString(),
                test.HasHistoricalDiscrepancy,
                test.IsHistoricalDiscrepancyResolved,
                test.DiscrepancyNotes
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = hasDiscrepancy && !isResolved
                ? $"CẢNH BÁO BẤT ĐỒNG NHÓM MÁU bệnh nhân {patient.FullName} ({patient.PatientCode}): lịch sử {previousGroupLabel}, mẫu {sample.SampleCode} định được {newGroupLabel}. Đã chặn làm phản ứng chéo chờ kiểm tra lại."
                : $"Ghi nhận định nhóm máu 2 phương pháp ({newGroupLabel}) và sàng lọc KTBT ({FormatAntibodyScreenText(test.AntibodyScreenResult)}) cho bệnh nhân {patient.FullName} ({patient.PatientCode}).",
            CreatedAt = nowUtc
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        if (hasDiscrepancy && !isResolved && _notificationService != null)
        {
            try
            {
                var alertTitle = $"CẢNH BÁO BẤT ĐỒNG NHÓM MÁU bệnh nhân {patient.FullName} ({patient.PatientCode})";
                var alertContent =
                    $"Phiếu {bloodRequest.RequestCode}: Hồ sơ lịch sử ghi nhận nhóm máu {previousGroupLabel}, nhưng mẫu {sample.SampleCode} định nhóm 2 phương pháp ra {newGroupLabel}. Hệ thống đã CHẶN thực hiện phản ứng chéo — vui lòng kiểm tra lại định danh bệnh nhân và lấy mẫu đối chứng ngay!";

                await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: alertTitle,
                    Content: alertContent,
                    NotificationType: "PATIENT_BLOOD_GROUP_DISCREPANCY",
                    SourceModule: "Clinical",
                    PermissionCode: "LAB_APPROVE",
                    SourceEventId: test.TestId,
                    DeduplicationKeyPrefix: $"patient-abo-discrepancy:lab:{test.TestId}",
                    ResourceType: "BLOOD_REQUEST",
                    ResourceId: bloodRequest.RequestId,
                    ActionPath: "/inventory/crossmatch",
                    Priority: NotificationPriority.Critical,
                    EnqueueEmail: true,
                    EmailCategoryLabel: "Cảnh báo bất đồng nhóm máu bệnh nhân",
                    EmailCtaLabel: "Mở xét nghiệm hòa hợp",
                    RequiresAck: true));

                await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: alertTitle,
                    Content: alertContent,
                    NotificationType: "PATIENT_BLOOD_GROUP_DISCREPANCY",
                    SourceModule: "Clinical",
                    PermissionCode: "BLOOD_REQUEST_APPROVE",
                    SourceEventId: test.TestId,
                    DeduplicationKeyPrefix: $"patient-abo-discrepancy:coord:{test.TestId}",
                    ResourceType: "BLOOD_REQUEST",
                    ResourceId: bloodRequest.RequestId,
                    ActionPath: "/inventory/crossmatch",
                    Priority: NotificationPriority.Critical,
                    RequiresAck: true));
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Không thể gửi cảnh báo bất đồng nhóm máu bệnh nhân cho phiếu {RequestCode}.", bloodRequest.RequestCode);
            }
        }

        test.Sample = sample;
        test.PerformedByUser = actor;
        return ToImmunoDto(test);
    }

    public async Task<CrossmatchTestDto> RecordCrossmatchTestAsync(
        RecordCrossmatchTestRequest request,
        Guid userId,
        string? ipAddress)
    {
        var actor = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin kỹ thuật viên xét nghiệm không hợp lệ.");

        if (request.AllocationId == Guid.Empty || request.SampleId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã lượt giữ chỗ hoặc mã ống mẫu máu không hợp lệ.");
        }

        var nowUtc = DateTime.UtcNow;
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var allocation = await _context.BloodAllocations
            .Include(a => a.Bag)
                .ThenInclude(b => b!.ComponentType)
            .Include(a => a.Request)
                .ThenInclude(r => r!.Doctor)
            .Include(a => a.Request)
                .ThenInclude(r => r!.Patient)
            .Include(a => a.Crossmatch)
            .FirstOrDefaultAsync(a => a.AllocationId == request.AllocationId);

        if (allocation == null || allocation.Request == null || allocation.Bag == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy lượt phân bổ túi máu #{request.AllocationId}.");
        }

        if (allocation.Status is AllocationStatus.CANCELLED or AllocationStatus.RETURNED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lượt phân bổ túi máu đã bị hủy hoặc hoàn trả, không thể ghi nhận phản ứng chéo.");
        }

        var sample = await _context.PatientBloodSamples
            .FirstOrDefaultAsync(s => s.SampleId == request.SampleId);

        if (sample == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy ống mẫu máu bệnh nhân với mã #{request.SampleId}.");
        }

        var patient = await EnsurePatientForRequestAsync(allocation.Request, nowUtc);
        if (sample.PatientId != patient.PatientId)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Ống mẫu máu không khớp với bệnh nhân của phiếu yêu cầu này.");
        }

        if (!sample.IsAcceptable)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Ống mẫu {sample.SampleCode} không đạt tiêu chuẩn, không thể dùng làm phản ứng chéo.");
        }

        if (IsSampleExpired(sample, nowUtc))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Ống mẫu {sample.SampleCode} đã quá hạn hiệu lực (72 giờ / 7 ngày). Vui lòng lấy ống mẫu mới.");
        }

        // Kiểm tra đã có định nhóm 2 PP & không còn bất đồng chưa giải quyết
        var latestImmuno = await _context.PatientImmunohematologyTests
            .AsNoTracking()
            .Where(t => t.SampleId == sample.SampleId || t.RequestId == allocation.RequestId)
            .OrderByDescending(t => t.PerformedAt)
            .FirstOrDefaultAsync();

        if (latestImmuno == null)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Vui lòng thực hiện Định nhóm 2 phương pháp & Sàng lọc kháng thể bất thường trên ống mẫu trước khi ghi nhận phản ứng chéo 3 môi trường.");
        }

        if (latestImmuno.HasHistoricalDiscrepancy && !latestImmuno.IsHistoricalDiscrepancyResolved)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Bệnh nhân đang có bất đồng nhóm máu với hồ sơ lịch sử chưa được xác minh giải quyết. Hệ thống chặn ghi nhận phản ứng chéo.");
        }

        var overallResult = ComputeCrossmatchOverall(
            request.Saline22CResult,
            request.Incubation37CResult,
            request.AhgGelcardResult,
            request.AutoControlResult);

        var hasActiveDispatch = await _context.BloodHandoverSessionItems
            .AsNoTracking()
            .AnyAsync(si =>
                si.AllocationId == allocation.AllocationId &&
                si.HandoverSession != null &&
                si.HandoverSession.Status == HandoverSessionStatus.DISPATCHED &&
                si.HandoverSession.ExpiresAt > nowUtc);

        var isRetrospective = allocation.Status is AllocationStatus.ISSUED or AllocationStatus.COMPLETED ||
                              allocation.IssuedAt.HasValue ||
                              hasActiveDispatch;

        CrossmatchTest crossmatch;
        var isUpdate = allocation.Crossmatch != null &&
                       allocation.Crossmatch.SampleId == sample.SampleId &&
                       allocation.Crossmatch.OverallResult is CrossmatchOverallResult.PENDING or CrossmatchOverallResult.PARTIAL_22C_COMPATIBLE;

        if (isUpdate)
        {
            crossmatch = allocation.Crossmatch!;
            crossmatch.Saline22CResult = request.Saline22CResult;
            crossmatch.Incubation37CResult = request.Incubation37CResult;
            crossmatch.AhgGelcardResult = request.AhgGelcardResult;
            crossmatch.AutoControlResult = request.AutoControlResult;
            crossmatch.OverallResult = overallResult;
            crossmatch.IsRetrospective = crossmatch.IsRetrospective || isRetrospective;
            crossmatch.SegmentRetentionUntil ??= nowUtc.AddDays(SampleAndSegmentRetentionDays);
            crossmatch.UpdatedBy = userId;
            crossmatch.UpdatedAt = nowUtc;
            crossmatch.Notes = notes;
        }
        else
        {
            crossmatch = new CrossmatchTest
            {
                AllocationId = allocation.AllocationId,
                RequestId = allocation.RequestId,
                BagId = allocation.BagId,
                SampleId = sample.SampleId,
                Saline22CResult = request.Saline22CResult,
                Incubation37CResult = request.Incubation37CResult,
                AhgGelcardResult = request.AhgGelcardResult,
                AutoControlResult = request.AutoControlResult,
                OverallResult = overallResult,
                IsRetrospective = isRetrospective,
                SegmentRetentionUntil = nowUtc.AddDays(SampleAndSegmentRetentionDays),
                PerformedBy = userId,
                PerformedAt = nowUtc,
                Notes = notes
            };
            _context.CrossmatchTests.Add(crossmatch);
            await _context.SaveChangesAsync();
            allocation.CrossmatchId = crossmatch.CrossmatchId;
        }

        await _context.SaveChangesAsync();

        _context.AuditLogs.Add(new AuditLog
        {
            TableName = "crossmatch_tests",
            RecordId = crossmatch.CrossmatchId,
            ActionType = isUpdate ? ActionType.UPDATE : ActionType.INSERT,
            OldState = null,
            NewState = JsonSerializer.Serialize(new
            {
                crossmatch.CrossmatchId,
                crossmatch.AllocationId,
                bagBarcode = allocation.Bag.Barcode,
                sample.SampleCode,
                saline22C = crossmatch.Saline22CResult.ToString(),
                incubation37C = crossmatch.Incubation37CResult.ToString(),
                ahgGelcard = crossmatch.AhgGelcardResult.ToString(),
                autoControl = crossmatch.AutoControlResult.ToString(),
                overallResult = crossmatch.OverallResult.ToString(),
                crossmatch.IsRetrospective,
                crossmatch.SegmentRetentionUntil
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = AuditLogHelper.TruncateSafe(
                $"Ghi nhận phản ứng chéo {(crossmatch.IsRetrospective ? "hồi cứu " : string.Empty)}cho túi {allocation.Bag.Barcode} (phiếu {allocation.Request.RequestCode}): {FormatCrossmatchOverallText(overallResult)}."),
            CreatedAt = nowUtc
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        if (_notificationService != null)
        {
            if (overallResult == CrossmatchOverallResult.INCOMPATIBLE)
            {
                await SendIncompatibleCrossmatchAlertsAsync(allocation, crossmatch, isRetrospective);
            }
            else if (!isRetrospective && EvaluateAllocationDispatchReadiness(allocation.Request.IssuanceMode, crossmatch).CanDispatch)
            {
                await SendCrossmatchReadyNotificationsAsync(allocation, crossmatch, userId);
            }
        }

        crossmatch.Sample = sample;
        if (isUpdate)
        {
            crossmatch.UpdatedByUser = actor;
            crossmatch.PerformedByUser ??= await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == crossmatch.PerformedBy);
        }
        else
        {
            crossmatch.PerformedByUser = actor;
        }

        return ToCrossmatchDto(crossmatch, allocation.Bag);
    }

    private async Task SendCrossmatchReadyNotificationsAsync(
        BloodAllocation allocation,
        CrossmatchTest crossmatch,
        Guid performedByUserId)
    {
        try
        {
            var req = allocation.Request!;
            var bag = allocation.Bag!;
            var resultText = FormatCrossmatchOverallText(crossmatch.OverallResult);

            // Nhịp 2a: Báo KTV Kho & Điều phối túi máu đã đạt hòa hợp, sẵn sàng mở lô xuất kho
            await _notificationService!.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                Title: $"Túi {bag.Barcode} đạt hòa hợp - sẵn sàng mở lô xuất ({req.RequestCode})",
                Content: $"Phòng Xét nghiệm vừa xác nhận túi máu {bag.Barcode} cho người bệnh {req.PatientName} ({req.RequestCode}) đạt kết quả: {resultText}. KTV Kho có thể mở lô xuất bàn giao cho khoa lâm sàng.",
                NotificationType: "CROSSMATCH_PASSED_READY_FOR_HANDOVER",
                SourceModule: "Clinical",
                PermissionCode: "BLOOD_REQUEST_APPROVE",
                ExcludeUserId: performedByUserId,
                SourceEventId: crossmatch.CrossmatchId,
                DeduplicationKeyPrefix: $"crossmatch-ready:bbnk:{crossmatch.CrossmatchId}:{crossmatch.OverallResult}",
                ResourceType: "BLOOD_REQUEST",
                ResourceId: req.RequestId,
                ActionPath: "/coordination/handover",
                Priority: NotificationPriority.Normal,
                RequiresAck: false));

            // Nhịp 2b: Báo Khoa Lâm sàng khi toàn bộ túi đang giữ chỗ của phiếu đã đạt điều kiện xuất kho (tránh báo sớm/lẻ tẻ)
            if (req.Status == RequestStatus.READY && req.IssuanceMode != IssuanceMode.EMERGENCY_BYPASS)
            {
                var reservedAllocations = await _context.BloodAllocations
                    .AsNoTracking()
                    .Include(a => a.Crossmatch)
                    .Where(a => a.RequestId == req.RequestId && a.Status == AllocationStatus.RESERVED)
                    .ToListAsync();

                var allReady = reservedAllocations.Count > 0 &&
                               reservedAllocations.All(a =>
                                   EvaluateAllocationDispatchReadiness(req.IssuanceMode, a.Crossmatch).CanDispatch);

                if (allReady)
                {
                    var departmentId = req.Doctor?.DepartmentId;
                    if (departmentId.HasValue || req.DoctorId.HasValue)
                    {
                        await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                            Title: $"Phiếu {req.RequestCode} đã đạt hòa hợp - sẵn sàng bàn giao",
                            Content: $"Toàn bộ {reservedAllocations.Count} túi máu giữ chỗ cho người bệnh {req.PatientName} ({req.RequestCode}) đã đạt xét nghiệm hòa hợp ({resultText}). Khoa lâm sàng sẵn sàng tiếp nhận khi Ngân hàng máu mở lô xuất.",
                            NotificationType: "BLOOD_REQUEST_READY",
                            SourceModule: "Clinical",
                            UserIds: req.DoctorId.HasValue ? new[] { req.DoctorId.Value } : null,
                            PermissionCode: "BLOOD_HANDOVER_EDIT",
                            DepartmentId: departmentId,
                            SourceEventId: req.RequestId,
                            DeduplicationKeyPrefix: $"blood-request-crossmatch-ready:{req.RequestId}:{crossmatch.CrossmatchId}",
                            ResourceType: "BLOOD_REQUEST",
                            ResourceId: req.RequestId,
                            ActionPath: "/clinical/requests",
                            Priority: NotificationPriority.Normal,
                            RequiresAck: false));
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Không thể gửi thông báo đạt hòa hợp cho Crossmatch #{CrossmatchId}.", crossmatch.CrossmatchId);
        }
    }

    private async Task SendIncompatibleCrossmatchAlertsAsync(
        BloodAllocation allocation,
        CrossmatchTest crossmatch,
        bool isRetrospective)
    {
        try
        {
            var req = allocation.Request!;
            var bag = allocation.Bag!;
            var departmentId = req.Doctor?.DepartmentId;

            if (isRetrospective)
            {
                var title = $"[KHẨN CẤP] PHẢN ỨNG CHÉO HỒI CỨU KHÔNG HÒA HỢP - DỪNG TRUYỀN TÚI {bag.Barcode}";
                var content =
                    $"DỪNG TRUYỀN NGAY LẬP TỨC! Túi máu {bag.Barcode} đã xuất kho cho bệnh nhân {req.PatientName} ({req.PatientCode}) - phiếu {req.RequestCode} cho kết quả phản ứng chéo hồi cứu KHÔNG HÒA HỢP. Vui lòng ngừng truyền lập tức, theo dõi sát sinh hiệu bệnh nhân và liên hệ Khoa Huyết học!";

                if (departmentId.HasValue || req.DoctorId.HasValue)
                {
                    await _notificationService!.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                        Title: title,
                        Content: content,
                        NotificationType: "RETROSPECTIVE_CROSSMATCH_INCOMPATIBLE",
                        SourceModule: "Clinical",
                        UserIds: req.DoctorId.HasValue ? new[] { req.DoctorId.Value } : null,
                        PermissionCode: "TRANSFUSION_EDIT",
                        DepartmentId: departmentId,
                        SourceEventId: crossmatch.CrossmatchId,
                        DeduplicationKeyPrefix: $"retro-crossmatch-incompat:clin:{crossmatch.CrossmatchId}",
                        ResourceType: "BLOOD_REQUEST",
                        ResourceId: req.RequestId,
                        ActionPath: "/clinical/requests",
                        Priority: NotificationPriority.Critical,
                        EnqueueEmail: true,
                        EmailCategoryLabel: "Báo động đỏ: Phản ứng chéo hồi cứu không hòa hợp",
                        EmailCtaLabel: "Xem phiếu yêu cầu máu",
                        RequiresAck: true));
                }

                await _notificationService!.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: title,
                    Content: content,
                    NotificationType: "RETROSPECTIVE_CROSSMATCH_INCOMPATIBLE",
                    SourceModule: "Clinical",
                    PermissionCode: "BLOOD_REQUEST_APPROVE",
                    SourceEventId: crossmatch.CrossmatchId,
                    DeduplicationKeyPrefix: $"retro-crossmatch-incompat:bbnk:{crossmatch.CrossmatchId}",
                    ResourceType: "BLOOD_REQUEST",
                    ResourceId: req.RequestId,
                    ActionPath: "/inventory/crossmatch",
                    Priority: NotificationPriority.Critical,
                    EnqueueEmail: true,
                    EmailCategoryLabel: "Báo động đỏ: Phản ứng chéo hồi cứu không hòa hợp",
                    EmailCtaLabel: "Mở xét nghiệm hòa hợp",
                    RequiresAck: true));
            }
            else
            {
                await _notificationService!.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: $"Phản ứng chéo không hòa hợp: túi {bag.Barcode} (phiếu {req.RequestCode})",
                    Content: $"Túi máu {bag.Barcode} đang giữ chỗ cho người bệnh {req.PatientName} ({req.RequestCode}) có kết quả phản ứng chéo KHÔNG HÒA HỢP. Hệ thống đã chặn xuất kho túi này — vui lòng chọn túi thay thế.",
                    NotificationType: "CROSSMATCH_INCOMPATIBLE",
                    SourceModule: "Clinical",
                    PermissionCode: "BLOOD_REQUEST_APPROVE",
                    SourceEventId: crossmatch.CrossmatchId,
                    DeduplicationKeyPrefix: $"crossmatch-incompat:{crossmatch.CrossmatchId}",
                    ResourceType: "BLOOD_REQUEST",
                    ResourceId: req.RequestId,
                    ActionPath: "/coordination/handover",
                    Priority: NotificationPriority.Normal,
                    RequiresAck: false));
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Không thể gửi cảnh báo phản ứng chéo không hòa hợp cho Crossmatch #{CrossmatchId}.", crossmatch.CrossmatchId);
        }
    }

    private static CrossmatchOverallResult ComputeCrossmatchOverall(
        CrossmatchPhaseResult saline22C,
        CrossmatchPhaseResult incubation37C,
        CrossmatchPhaseResult ahgGelcard,
        CrossmatchPhaseResult autoControl)
    {
        if (saline22C == CrossmatchPhaseResult.INCOMPATIBLE ||
            incubation37C == CrossmatchPhaseResult.INCOMPATIBLE ||
            ahgGelcard == CrossmatchPhaseResult.INCOMPATIBLE ||
            autoControl == CrossmatchPhaseResult.INCOMPATIBLE)
        {
            return CrossmatchOverallResult.INCOMPATIBLE;
        }

        if (saline22C == CrossmatchPhaseResult.COMPATIBLE &&
            incubation37C == CrossmatchPhaseResult.COMPATIBLE &&
            ahgGelcard == CrossmatchPhaseResult.COMPATIBLE &&
            autoControl == CrossmatchPhaseResult.COMPATIBLE)
        {
            return CrossmatchOverallResult.COMPATIBLE;
        }

        if (saline22C == CrossmatchPhaseResult.COMPATIBLE)
        {
            return CrossmatchOverallResult.PARTIAL_22C_COMPATIBLE;
        }

        return CrossmatchOverallResult.PENDING;
    }

    private async Task<Patient> EnsurePatientForRequestAsync(BloodRequest bloodRequest, DateTime nowUtc)
    {
        if (bloodRequest.Patient != null)
        {
            return bloodRequest.Patient;
        }

        if (bloodRequest.PatientId.HasValue)
        {
            var byId = await _context.Patients.FirstOrDefaultAsync(p => p.PatientId == bloodRequest.PatientId.Value);
            if (byId != null)
            {
                return byId;
            }
        }

        var byCode = await _context.Patients
            .FirstOrDefaultAsync(p => EF.Functions.ILike(p.PatientCode, bloodRequest.PatientCode));

        if (byCode != null)
        {
            bloodRequest.PatientId = byCode.PatientId;
            return byCode;
        }

        var created = new Patient
        {
            PatientCode = bloodRequest.PatientCode.Trim().ToUpperInvariant(),
            FullName = bloodRequest.PatientName.Trim(),
            Gender = bloodRequest.PatientGender,
            DateOfBirth = bloodRequest.PatientDateOfBirth,
            CreatedAt = nowUtc
        };
        _context.Patients.Add(created);
        await _context.SaveChangesAsync();
        bloodRequest.PatientId = created.PatientId;
        return created;
    }

    private async Task<string> GenerateSampleCodeAsync(DateTime nowUtc)
    {
        var localDate = VietnamClock.ConvertUtcToVietnam(nowUtc);
        var prefix = $"SMP-{localDate:yyyyMMdd}-";
        var countToday = await _context.PatientBloodSamples.CountAsync(s => s.SampleCode.StartsWith(prefix));
        var seq = countToday + 1;
        var code = $"{prefix}{seq:D4}";
        while (await _context.PatientBloodSamples.AnyAsync(s => s.SampleCode == code))
        {
            seq++;
            code = $"{prefix}{seq:D4}";
        }
        return code;
    }

    private static PatientBloodSampleDto ToSampleDto(PatientBloodSample s, DateTime nowUtc) => new()
    {
        SampleId = s.SampleId,
        SampleCode = s.SampleCode,
        PatientId = s.PatientId,
        RequestId = s.RequestId,
        CollectedAt = s.CollectedAt,
        ReceivedAt = s.ReceivedAt,
        ReceivedByName = s.ReceivedByUser?.FullName,
        HasRecentTransfusionOrPregnancy = s.HasRecentTransfusionOrPregnancy,
        ExpiresAt = s.ExpiresAt,
        RetentionUntil = s.RetentionUntil,
        Condition = s.Condition,
        ConditionText = FormatSampleConditionText(s.Condition),
        IsAcceptable = s.IsAcceptable,
        IsExpired = IsSampleExpired(s, nowUtc),
        RejectionNotes = s.RejectionNotes,
        StorageLocationNote = s.StorageLocationNote
    };

    private static PatientImmunohematologyTestDto ToImmunoDto(PatientImmunohematologyTest t) => new()
    {
        TestId = t.TestId,
        SampleId = t.SampleId,
        SampleCode = t.Sample?.SampleCode ?? string.Empty,
        PatientId = t.PatientId,
        RequestId = t.RequestId,
        AboForward = t.AboForward,
        AboReverse = t.AboReverse,
        ConfirmedBloodType = t.ConfirmedBloodType,
        ConfirmedRh = t.ConfirmedRh,
        ConfirmedBloodGroup = BloodCompatibilityRules.FormatBloodGroup(t.ConfirmedBloodType, t.ConfirmedRh),
        AntibodyScreenResult = t.AntibodyScreenResult,
        AntibodyScreenResultText = FormatAntibodyScreenText(t.AntibodyScreenResult),
        AntibodyDetails = t.AntibodyDetails,
        HasHistoricalDiscrepancy = t.HasHistoricalDiscrepancy,
        DiscrepancyNotes = t.DiscrepancyNotes,
        IsHistoricalDiscrepancyResolved = t.IsHistoricalDiscrepancyResolved,
        PerformedByName = t.PerformedByUser?.FullName,
        PerformedAt = t.PerformedAt,
        Notes = t.Notes
    };

    private static CrossmatchTestDto ToCrossmatchDto(CrossmatchTest c, BloodBag? bag) => new()
    {
        CrossmatchId = c.CrossmatchId,
        AllocationId = c.AllocationId,
        RequestId = c.RequestId,
        BagId = c.BagId,
        BagBarcode = bag?.Barcode ?? string.Empty,
        BagBloodGroup = bag != null ? BloodCompatibilityRules.FormatBloodGroup(bag.BloodType, bag.RhFactor) : string.Empty,
        BagComponentName = bag?.ComponentType?.TypeName ?? string.Empty,
        SampleId = c.SampleId,
        SampleCode = c.Sample?.SampleCode ?? string.Empty,
        Saline22CResult = c.Saline22CResult,
        Incubation37CResult = c.Incubation37CResult,
        AhgGelcardResult = c.AhgGelcardResult,
        AutoControlResult = c.AutoControlResult,
        OverallResult = c.OverallResult,
        OverallResultText = FormatCrossmatchOverallText(c.OverallResult),
        IsRetrospective = c.IsRetrospective,
        SegmentRetentionUntil = c.SegmentRetentionUntil,
        PerformedByName = c.PerformedByUser?.FullName,
        PerformedAt = c.PerformedAt,
        UpdatedByName = c.UpdatedByUser?.FullName,
        UpdatedAt = c.UpdatedAt,
        Notes = c.Notes
    };
}
