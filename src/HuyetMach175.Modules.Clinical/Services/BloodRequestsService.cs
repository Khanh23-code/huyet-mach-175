using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Clinical.DTOs.BloodRequests;
using HuyetMach175.Modules.Clinical.DTOs.Common;
using HuyetMach175.Modules.Clinical.Mappings;
using HuyetMach175.Modules.Clinical.Processing;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using HuyetMach175.SharedKernel.Notifications;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HuyetMach175.Modules.Clinical.Services;

public class BloodRequestsService : IBloodRequestsService
{
    private readonly ApplicationDbContext _context;
    private readonly INotificationIngestionService? _notificationService;
    private readonly ILogger<BloodRequestsService>? _logger;

    public BloodRequestsService(
        ApplicationDbContext context,
        INotificationIngestionService? notificationService = null,
        ILogger<BloodRequestsService>? logger = null)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<CreateBloodRequestResponse> CreateBloodRequestAsync(CreateBloodRequestDto request, Guid doctorId, string? ipAddress)
    {
        await BloodRequestProcessing.EnsureActiveUserAsync(_context, doctorId, "Thông tin bác sĩ đăng nhập không hợp lệ.");

        var header = BloodRequestProcessing.ValidateCreateBloodRequest(request);
        var (resolvedPatientId, resolvedPatientCode, resolvedPatientName, resolvedGender, resolvedDob) =
            await ResolvePatientSnapshotAsync(
                request.PatientId,
                header.PatientCode,
                header.PatientName,
                header.PatientGender,
                request.PatientDateOfBirth);

        var componentTypeIds = request.Items.Select(i => i.ComponentTypeId).Distinct().ToList();
        var componentTypesById = await _context.BloodComponentTypes
            .AsNoTracking()
            .Where(c => componentTypeIds.Contains(c.ComponentTypeId))
            .ToDictionaryAsync(c => c.ComponentTypeId);

        var missingComponentIds = componentTypeIds.Where(id => !componentTypesById.ContainsKey(id)).ToList();
        if (missingComponentIds.Count > 0)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy loại chế phẩm máu với ID: {string.Join(", ", missingComponentIds)}.");
        }

        var resolvedItems = request.Items.Select(item =>
        {
            var compCode = componentTypesById[item.ComponentTypeId].TypeCode;
            var volumeMl = item.RequestedVolumeMl > 0
                ? item.RequestedVolumeMl
                : item.RequestedUnits * BloodVolumeAllocationPolicy.ResolveStandardBagVolumeMl(compCode);
            var estimatedUnits = BloodVolumeAllocationPolicy.EstimateUnits(volumeMl, compCode);
            return (item.ComponentTypeId, ComponentCode: compCode, RequestedVolumeMl: volumeMl, RequestedUnits: estimatedUnits);
        }).ToList();

        var now = DateTime.UtcNow;

        return await PostgresExceptionHelper.ExecuteWithUniqueRetryAsync(
            _context,
            async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                var requestCode = await BloodRequestProcessing.GenerateRequestCodeAsync(_context, now);
                var status = request.IsDraft ? RequestStatus.DRAFT : RequestStatus.PENDING;

                var entity = new BloodRequest
                {
                    RequestCode = requestCode,
                    DoctorId = doctorId,
                    PatientId = resolvedPatientId,
                    PatientCode = resolvedPatientCode,
                    PatientName = resolvedPatientName,
                    PatientGender = resolvedGender,
                    PatientDateOfBirth = resolvedDob,
                    PatientBloodType = request.PatientBloodType,
                    PatientRh = request.PatientRh,
                    UrgencyLevel = request.UrgencyLevel,
                    HasRecentTransfusionOrPregnancy = request.HasRecentTransfusionOrPregnancy,
                    IssuanceMode = header.IssuanceMode,
                    PhysicianEmergencyApproval = header.PhysicianEmergencyApproval,
                    Diagnosis = request.Diagnosis?.Trim(),
                    Status = status,
                    CreatedAt = now
                };

                _context.BloodRequests.Add(entity);
                await _context.SaveChangesAsync();

                foreach (var item in resolvedItems)
                {
                    _context.BloodRequestItems.Add(new BloodRequestItem
                    {
                        RequestId = entity.RequestId,
                        ComponentTypeId = item.ComponentTypeId,
                        RequestedUnits = item.RequestedUnits,
                        AllocatedUnits = 0,
                        RequestedVolumeMl = item.RequestedVolumeMl,
                        AllocatedVolumeMl = 0,
                        IsFulfilledWithinTolerance = false
                    });
                }

                var totalRequestedVolumeMl = resolvedItems.Sum(i => i.RequestedVolumeMl);
                var auditLog = new AuditLog
                {
                    TableName = "blood_requests",
                    RecordId = entity.RequestId,
                    ActionType = ActionType.INSERT,
                    OldState = null,
                    NewState = JsonSerializer.Serialize(new
                    {
                        requestId = entity.RequestId,
                        requestCode = entity.RequestCode,
                        doctorId = entity.DoctorId,
                        patientCode = entity.PatientCode,
                        patientName = entity.PatientName,
                        patientId = entity.PatientId,
                        patientGender = entity.PatientGender,
                        patientDateOfBirth = entity.PatientDateOfBirth,
                        patientBloodType = entity.PatientBloodType?.ToString(),
                        patientRh = entity.PatientRh?.ToString(),
                        urgencyLevel = entity.UrgencyLevel.ToString(),
                        hasRecentTransfusionOrPregnancy = entity.HasRecentTransfusionOrPregnancy,
                        issuanceMode = entity.IssuanceMode.ToString(),
                        physicianEmergencyApproval = entity.PhysicianEmergencyApproval,
                        status = entity.Status.ToString(),
                        totalRequestedVolumeMl,
                        totalRequestedUnits = resolvedItems.Sum(i => i.RequestedUnits),
                        items = resolvedItems.Select(i => new
                        {
                            componentTypeId = i.ComponentTypeId,
                            componentCode = i.ComponentCode.ToString(),
                            requestedVolumeMl = i.RequestedVolumeMl,
                            estimatedUnits = i.RequestedUnits
                        }).ToList()
                    }),
                    PerformedBy = doctorId,
                    IpAddress = ipAddress,
                    ChangeReason = request.IsDraft
                        ? $"Lưu nháp phiếu yêu cầu máu {entity.RequestCode} ({totalRequestedVolumeMl} ml) cho người bệnh {entity.PatientName} ({entity.PatientCode})."
                        : $"Tạo và gửi phiếu yêu cầu máu {entity.RequestCode} ({totalRequestedVolumeMl} ml) cho người bệnh {entity.PatientName} ({entity.PatientCode}).",
                    CreatedAt = now
                };

                _context.AuditLogs.Add(auditLog);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                var response = new CreateBloodRequestResponse
                {
                    RequestId = entity.RequestId,
                    RequestCode = entity.RequestCode,
                    Status = entity.Status,
                    CreatedAt = entity.CreatedAt
                };

                if (!request.IsDraft)
                {
                    await NotifyBloodRequestSubmittedAsync(
                        entity.RequestId,
                        entity.RequestCode,
                        entity.PatientName,
                        entity.UrgencyLevel,
                        doctorId);
                }

                return response;
            },
            "Không thể sinh mã phiếu yêu cầu máu do có nhiều yêu cầu đồng thời. Vui lòng thử lại.");
    }

    public async Task<BloodRequestDetailDto> UpdateDraftBloodRequestAsync(Guid id, UpdateBloodRequestDto request, Guid doctorId, string? ipAddress)
    {
        if (id == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu yêu cầu máu không hợp lệ.");
        }

        await BloodRequestProcessing.EnsureActiveUserAsync(_context, doctorId, "Thông tin bác sĩ đăng nhập không hợp lệ.");

        var header = BloodRequestProcessing.ValidateUpdateBloodRequest(request);
        var (resolvedPatientId, resolvedPatientCode, resolvedPatientName, resolvedGender, resolvedDob) =
            await ResolvePatientSnapshotAsync(
                request.PatientId,
                header.PatientCode,
                header.PatientName,
                header.PatientGender,
                request.PatientDateOfBirth);

        var componentTypeIds = request.Items.Select(i => i.ComponentTypeId).Distinct().ToList();
        var componentTypesById = await _context.BloodComponentTypes
            .AsNoTracking()
            .Where(c => componentTypeIds.Contains(c.ComponentTypeId))
            .ToDictionaryAsync(c => c.ComponentTypeId);

        var missingComponentIds = componentTypeIds.Where(cid => !componentTypesById.ContainsKey(cid)).ToList();
        if (missingComponentIds.Count > 0)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy loại chế phẩm máu với ID: {string.Join(", ", missingComponentIds)}.");
        }

        var resolvedItems = request.Items.Select(item =>
        {
            var compCode = componentTypesById[item.ComponentTypeId].TypeCode;
            var volumeMl = item.RequestedVolumeMl > 0
                ? item.RequestedVolumeMl
                : item.RequestedUnits * BloodVolumeAllocationPolicy.ResolveStandardBagVolumeMl(compCode);
            var estimatedUnits = BloodVolumeAllocationPolicy.EstimateUnits(volumeMl, compCode);
            return (item.ComponentTypeId, ComponentCode: compCode, RequestedVolumeMl: volumeMl, RequestedUnits: estimatedUnits);
        }).ToList();

        var now = DateTime.UtcNow;
        var diagnosisTrimmed = request.Diagnosis?.Trim();

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var existingRequest = await _context.BloodRequests
            .AsNoTracking()
            .Include(r => r.Items)
            .FirstOrDefaultAsync(r => r.RequestId == id);

        if (existingRequest == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu yêu cầu máu với mã #{id}.");
        }

        if (existingRequest.DoctorId != doctorId)
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Bạn chỉ có quyền chỉnh sửa phiếu yêu cầu máu nháp do chính mình tạo.");
        }

        if (existingRequest.Status != RequestStatus.DRAFT)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Phiếu yêu cầu {existingRequest.RequestCode} đang ở trạng thái '{existingRequest.Status}', chỉ có thể chỉnh sửa khi ở trạng thái Bản nháp (DRAFT).");
        }

        var updatedRows = await _context.BloodRequests
            .Where(r => r.RequestId == id && r.DoctorId == doctorId && r.Status == RequestStatus.DRAFT)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(r => r.PatientId, resolvedPatientId)
                .SetProperty(r => r.PatientCode, resolvedPatientCode)
                .SetProperty(r => r.PatientName, resolvedPatientName)
                .SetProperty(r => r.PatientGender, resolvedGender)
                .SetProperty(r => r.PatientDateOfBirth, resolvedDob)
                .SetProperty(r => r.PatientBloodType, request.PatientBloodType)
                .SetProperty(r => r.PatientRh, request.PatientRh)
                .SetProperty(r => r.UrgencyLevel, request.UrgencyLevel)
                .SetProperty(r => r.HasRecentTransfusionOrPregnancy, request.HasRecentTransfusionOrPregnancy)
                .SetProperty(r => r.IssuanceMode, header.IssuanceMode)
                .SetProperty(r => r.PhysicianEmergencyApproval, header.PhysicianEmergencyApproval)
                .SetProperty(r => r.Diagnosis, diagnosisTrimmed));

        if (updatedRows == 0)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Phiếu yêu cầu {existingRequest.RequestCode} vừa được gửi hoặc không còn ở trạng thái Bản nháp (DRAFT).");
        }

        await _context.BloodRequestItems
            .Where(i => i.RequestId == id)
            .ExecuteDeleteAsync();

        foreach (var item in resolvedItems)
        {
            _context.BloodRequestItems.Add(new BloodRequestItem
            {
                RequestId = id,
                ComponentTypeId = item.ComponentTypeId,
                RequestedUnits = item.RequestedUnits,
                AllocatedUnits = 0,
                RequestedVolumeMl = item.RequestedVolumeMl,
                AllocatedVolumeMl = 0,
                IsFulfilledWithinTolerance = false
            });
        }

        var totalRequestedVolumeMl = resolvedItems.Sum(i => i.RequestedVolumeMl);
        _context.AuditLogs.Add(new AuditLog
        {
            TableName = "blood_requests",
            RecordId = id,
            ActionType = ActionType.UPDATE,
            OldState = JsonSerializer.Serialize(new
            {
                patientCode = existingRequest.PatientCode,
                patientName = existingRequest.PatientName,
                patientBloodType = existingRequest.PatientBloodType?.ToString(),
                patientRh = existingRequest.PatientRh?.ToString(),
                urgencyLevel = existingRequest.UrgencyLevel.ToString(),
                diagnosis = existingRequest.Diagnosis,
                status = existingRequest.Status.ToString(),
                totalRequestedVolumeMl = existingRequest.Items.Sum(i => i.RequestedVolumeMl),
                items = existingRequest.Items.Select(i => new { i.ComponentTypeId, i.RequestedVolumeMl, i.RequestedUnits }).ToList()
            }),
            NewState = JsonSerializer.Serialize(new
            {
                patientId = resolvedPatientId,
                patientCode = resolvedPatientCode,
                patientName = resolvedPatientName,
                patientGender = resolvedGender,
                patientDateOfBirth = resolvedDob,
                patientBloodType = request.PatientBloodType?.ToString(),
                patientRh = request.PatientRh?.ToString(),
                urgencyLevel = request.UrgencyLevel.ToString(),
                hasRecentTransfusionOrPregnancy = request.HasRecentTransfusionOrPregnancy,
                issuanceMode = header.IssuanceMode.ToString(),
                physicianEmergencyApproval = header.PhysicianEmergencyApproval,
                diagnosis = diagnosisTrimmed,
                status = RequestStatus.DRAFT.ToString(),
                totalRequestedVolumeMl,
                items = resolvedItems.Select(i => new { i.ComponentTypeId, i.RequestedVolumeMl, i.RequestedUnits }).ToList()
            }),
            PerformedBy = doctorId,
            IpAddress = ipAddress,
            ChangeReason = $"Cập nhật nội dung phiếu nháp {existingRequest.RequestCode} ({totalRequestedVolumeMl} ml).",
            CreatedAt = now
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return await GetBloodRequestByIdAsync(id, doctorId);
    }

    public async Task<SubmitBloodRequestResponse> SubmitDraftBloodRequestAsync(Guid id, Guid doctorId, string? ipAddress)
    {
        if (id == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu yêu cầu máu không hợp lệ.");
        }

        await BloodRequestProcessing.EnsureActiveUserAsync(_context, doctorId, "Thông tin bác sĩ đăng nhập không hợp lệ.");

        var now = DateTime.UtcNow;

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var existingRequest = await _context.BloodRequests
            .AsNoTracking()
            .Include(r => r.Items)
            .FirstOrDefaultAsync(r => r.RequestId == id);

        if (existingRequest == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu yêu cầu máu với mã #{id}.");
        }

        if (existingRequest.DoctorId != doctorId)
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Bạn chỉ có quyền gửi phiếu yêu cầu máu do chính mình tạo.");
        }

        if (existingRequest.Status != RequestStatus.DRAFT)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Phiếu yêu cầu {existingRequest.RequestCode} đang ở trạng thái '{existingRequest.Status}', chỉ có thể gửi phiếu đang ở trạng thái Bản nháp (DRAFT).");
        }

        if (existingRequest.Items.Count == 0 || existingRequest.Items.Any(i => i.RequestedVolumeMl <= 0))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Phiếu yêu cầu nháp {existingRequest.RequestCode} chưa có chế phẩm máu hợp lệ để gửi.");
        }

        BloodRequestProcessing.ValidateIssuanceRulesForSubmission(
            existingRequest.PatientBloodType,
            existingRequest.PatientRh,
            existingRequest.UrgencyLevel,
            existingRequest.IssuanceMode,
            existingRequest.PhysicianEmergencyApproval);

        var updatedRows = await _context.BloodRequests
            .Where(r => r.RequestId == id && r.DoctorId == doctorId && r.Status == RequestStatus.DRAFT)
            .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.Status, RequestStatus.PENDING));

        if (updatedRows == 0)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Phiếu yêu cầu {existingRequest.RequestCode} đã được gửi trước đó hoặc không còn ở trạng thái Bản nháp (DRAFT).");
        }

        _context.AuditLogs.Add(new AuditLog
        {
            TableName = "blood_requests",
            RecordId = id,
            ActionType = ActionType.STATUS_CHANGE,
            OldState = JsonSerializer.Serialize(new
            {
                requestId = existingRequest.RequestId,
                requestCode = existingRequest.RequestCode,
                status = RequestStatus.DRAFT.ToString()
            }),
            NewState = JsonSerializer.Serialize(new
            {
                requestId = existingRequest.RequestId,
                requestCode = existingRequest.RequestCode,
                status = RequestStatus.PENDING.ToString()
            }),
            PerformedBy = doctorId,
            IpAddress = ipAddress,
            ChangeReason = $"Gửi chính thức phiếu yêu cầu máu {existingRequest.RequestCode} từ bản nháp.",
            CreatedAt = now
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        await NotifyBloodRequestSubmittedAsync(
            existingRequest.RequestId,
            existingRequest.RequestCode,
            existingRequest.PatientName,
            existingRequest.UrgencyLevel,
            doctorId);

        return new SubmitBloodRequestResponse
        {
            RequestId = existingRequest.RequestId,
            RequestCode = existingRequest.RequestCode,
            Status = RequestStatus.PENDING,
            CurrentStep = BloodRequestMappings.ResolveCurrentStep(RequestStatus.PENDING),
            SubmittedAt = now
        };
    }

    public async Task<PagedResult<ClinicalBloodRequestDto>> GetClinicalBloodRequestsAsync(ClinicalBloodRequestFilterDto filter, Guid currentUserId)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, currentUserId, "Thông tin người dùng đăng nhập không hợp lệ.");

        BloodRequestProcessing.ValidatePagination(filter.PageNumber, filter.PageSize);

        var canViewAll = await BloodRequestProcessing.HasHospitalWideClinicalAccessAsync(
            _context,
            currentUserId,
            "BLOOD_REQUEST_ALL_VIEW",
            "BLOOD_REQUEST_APPROVE");

        var query = _context.BloodRequests
            .AsNoTracking()
            .Include(r => r.Doctor)
                .ThenInclude(d => d!.Department)
            .Include(r => r.Items)
            .AsQueryable();

        if (canViewAll)
        {
            query = query.Where(r => r.Status != RequestStatus.DRAFT || r.DoctorId == currentUserId);
        }
        else
        {
            var departmentId = currentUser.DepartmentId;
            query = query.Where(r =>
                r.DoctorId == currentUserId ||
                (r.Status != RequestStatus.DRAFT && r.Doctor != null && r.Doctor.DepartmentId == departmentId));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(r =>
                EF.Functions.ILike(r.RequestCode, $"%{kw}%") ||
                EF.Functions.ILike(r.PatientCode, $"%{kw}%") ||
                EF.Functions.ILike(r.PatientName, $"%{kw}%"));
        }

        if (!string.IsNullOrWhiteSpace(filter.UrgencyLevel))
        {
            if (!Enum.TryParse<UrgencyLevel>(filter.UrgencyLevel.Trim(), true, out var parsedUrgency))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Mức độ khẩn cấp '{filter.UrgencyLevel}' không hợp lệ.");
            }
            query = query.Where(r => r.UrgencyLevel == parsedUrgency);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            if (!Enum.TryParse<RequestStatus>(filter.Status.Trim(), true, out var parsedStatus))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Trạng thái phiếu '{filter.Status}' không hợp lệ.");
            }
            query = query.Where(r => r.Status == parsedStatus);
        }

        var totalCount = await query.CountAsync();

        var records = await query
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.RequestId)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        return new PagedResult<ClinicalBloodRequestDto>
        {
            Items = records.Select(r => r.ToClinicalDto()).ToList(),
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<BloodRequestDetailDto> GetBloodRequestByIdAsync(Guid id, Guid currentUserId)
    {
        if (id == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu yêu cầu máu không hợp lệ.");
        }

        var bloodRequest = await _context.BloodRequests
            .AsNoTracking()
            .Include(r => r.Doctor)
                .ThenInclude(d => d!.Department)
            .Include(r => r.Items)
                .ThenInclude(i => i.ComponentType)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.Bag)
                    .ThenInclude(b => b!.ComponentType)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.ReservedByUser)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.IssuedByUser)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.ReceivedByUser)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.Crossmatch)
            .FirstOrDefaultAsync(r => r.RequestId == id);

        if (bloodRequest == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu yêu cầu máu với mã #{id}.");
        }

        if (bloodRequest.DoctorId != currentUserId)
        {
            var canViewAll = await BloodRequestProcessing.HasHospitalWideClinicalAccessAsync(
                _context,
                currentUserId,
                "BLOOD_REQUEST_ALL_VIEW",
                "BLOOD_REQUEST_APPROVE");

            if (!canViewAll)
            {
                if (bloodRequest.Status == RequestStatus.DRAFT)
                {
                    throw new HttpException(StatusCodes.Status403Forbidden, "Bạn chỉ có quyền xem phiếu nháp do chính mình tạo.");
                }

                var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, currentUserId, "Thông tin người dùng đăng nhập không hợp lệ.");
                BloodRequestProcessing.EnsureSameDepartmentAccess(
                    currentUser,
                    bloodRequest,
                    "Bạn chỉ có quyền xem chi tiết phiếu yêu cầu máu thuộc khoa của mình.");
            }
        }

        return bloodRequest.ToDetailDto();
    }

    public async Task<RejectBloodRequestResponse> RejectBloodRequestAsync(Guid id, RejectBloodRequestDto request, Guid userId, string? ipAddress)
    {
        await BloodRequestProcessing.EnsureActiveUserAsync(_context, userId, "Thông tin người từ chối không hợp lệ.");

        if (id == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu yêu cầu máu không hợp lệ.");
        }

        var reason = request.RejectionReason?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lý do từ chối (rejectionReason) không được để trống.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var bloodRequest = await _context.BloodRequests
            .Include(r => r.Items)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.Bag)
            .FirstOrDefaultAsync(r => r.RequestId == id);

        if (bloodRequest == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu yêu cầu máu với mã #{id}.");
        }

        if (bloodRequest.Status != RequestStatus.PENDING)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Phiếu yêu cầu {bloodRequest.RequestCode} đang ở trạng thái '{bloodRequest.Status}', chỉ có thể từ chối phiếu đang chờ xử lý (PENDING).");
        }

        var oldStatus = bloodRequest.Status;
        var now = DateTime.UtcNow;

        var hasOpenHandoverSession = await _context.BloodHandoverSessions
            .AsNoTracking()
            .AnyAsync(s =>
                s.RequestId == bloodRequest.RequestId &&
                (s.Status == HandoverSessionStatus.PREPARING || s.Status == HandoverSessionStatus.DISPATCHED));

        if (hasOpenHandoverSession)
        {
            throw new HttpException(
                StatusCodes.Status409Conflict,
                $"Phiếu yêu cầu {bloodRequest.RequestCode} đang có phiên bàn giao chưa hoàn tất (PREPARING/DISPATCHED). Vui lòng hủy phiên bàn giao trước khi từ chối phiếu.");
        }

        var reservedAllocations = bloodRequest.Allocations
            .Where(a => a.Status == AllocationStatus.RESERVED)
            .ToList();

        var releasedBags = new List<BloodBag>();
        var lockedExpiredBags = new List<BloodBag>();
        foreach (var allocation in reservedAllocations)
        {
            allocation.Status = AllocationStatus.CANCELLED;

            if (allocation.Bag != null && allocation.Bag.Status == BagStatus.RESERVED)
            {
                if (allocation.Bag.ExpiredAt > now)
                {
                    allocation.Bag.Status = BagStatus.AVAILABLE;
                    releasedBags.Add(allocation.Bag);
                }
                else
                {
                    allocation.Bag.Status = BagStatus.LOCKED;
                    if (string.IsNullOrWhiteSpace(allocation.Bag.DiscardReason))
                    {
                        allocation.Bag.DiscardReason = "EXPIRED";
                    }
                    lockedExpiredBags.Add(allocation.Bag);
                }
            }
        }

        foreach (var item in bloodRequest.Items)
        {
            item.AllocatedUnits = 0;
        }

        bloodRequest.Status = RequestStatus.REJECTED;
        bloodRequest.RejectionReason = reason;

        var auditLog = new AuditLog
        {
            TableName = "blood_requests",
            RecordId = bloodRequest.RequestId,
            ActionType = ActionType.STATUS_CHANGE,
            OldState = JsonSerializer.Serialize(new
            {
                status = oldStatus.ToString(),
                reservedAllocationCount = reservedAllocations.Count
            }),
            NewState = JsonSerializer.Serialize(new
            {
                status = bloodRequest.Status.ToString(),
                rejectionReason = bloodRequest.RejectionReason,
                cancelledAllocationIds = reservedAllocations.Select(a => a.AllocationId).ToList(),
                releasedBagIds = releasedBags.Select(b => b.BagId).ToList(),
                lockedExpiredBagIds = lockedExpiredBags.Select(b => b.BagId).ToList()
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = $"Từ chối phiếu yêu cầu máu {bloodRequest.RequestCode}. Lý do: {reason}. Hoàn trả kho {releasedBags.Count} túi máu" +
                           (lockedExpiredBags.Count > 0 ? $" và khóa {lockedExpiredBags.Count} túi đã hết hạn" : "") + ".",
            CreatedAt = now
        };

        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        foreach (var bag in releasedBags)
        {
            _context.BloodBagStatusLogs.Add(new BloodBagStatusLog
            {
                BagId = bag.BagId,
                FromStatus = BagStatus.RESERVED,
                ToStatus = BagStatus.AVAILABLE,
                PerformedById = userId,
                AuditLogId = auditLog.LogId,
                Notes = $"Hoàn trả giữ chỗ do từ chối phiếu {bloodRequest.RequestCode}",
                CreatedAt = now
            });
        }

        foreach (var bag in lockedExpiredBags)
        {
            _context.BloodBagStatusLogs.Add(new BloodBagStatusLog
            {
                BagId = bag.BagId,
                FromStatus = BagStatus.RESERVED,
                ToStatus = BagStatus.LOCKED,
                PerformedById = userId,
                AuditLogId = auditLog.LogId,
                Notes = $"Khóa túi đã hết hạn khi từ chối phiếu {bloodRequest.RequestCode}",
                CreatedAt = now
            });
        }

        if (releasedBags.Count > 0 || lockedExpiredBags.Count > 0)
        {
            await _context.SaveChangesAsync();
        }

        await transaction.CommitAsync();

        return new RejectBloodRequestResponse
        {
            RequestId = bloodRequest.RequestId,
            RequestCode = bloodRequest.RequestCode,
            Status = bloodRequest.Status,
            CurrentStep = BloodRequestMappings.ResolveCurrentStep(bloodRequest.Status),
            RejectionReason = bloodRequest.RejectionReason,
            ReleasedBagCount = releasedBags.Count,
            RejectedAt = now
        };
    }

    public async Task<RejectBloodRequestResponse> CancelBloodRequestAsync(Guid id, CancelBloodRequestDto? request, Guid doctorId, string? ipAddress)
    {
        await BloodRequestProcessing.EnsureActiveUserAsync(_context, doctorId, "Thông tin bác sĩ hủy phiếu không hợp lệ.");

        if (id == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu yêu cầu máu không hợp lệ.");
        }

        var rawReason = request?.CancelReason?.Trim();
        var cancelReason = string.IsNullOrWhiteSpace(rawReason)
            ? "[Bác sĩ hủy phiếu] Hủy yêu cầu trước khi cấp phát"
            : AuditLogHelper.TruncateSafe($"[Bác sĩ hủy phiếu] {rawReason}", 255)!;

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var bloodRequest = await _context.BloodRequests
            .Include(r => r.Items)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.Bag)
            .FirstOrDefaultAsync(r => r.RequestId == id);

        if (bloodRequest == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu yêu cầu máu với mã #{id}.");
        }

        if (bloodRequest.DoctorId != doctorId)
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Bạn chỉ có quyền hủy phiếu yêu cầu máu do chính mình tạo.");
        }

        if (bloodRequest.Status != RequestStatus.DRAFT && bloodRequest.Status != RequestStatus.PENDING)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Phiếu yêu cầu {bloodRequest.RequestCode} đang ở trạng thái '{bloodRequest.Status}', chỉ có thể hủy phiếu Nháp (DRAFT) hoặc Chờ duyệt (PENDING).");
        }

        var hasOpenHandoverSession = await _context.BloodHandoverSessions
            .AsNoTracking()
            .AnyAsync(s =>
                s.RequestId == bloodRequest.RequestId &&
                (s.Status == HandoverSessionStatus.PREPARING || s.Status == HandoverSessionStatus.DISPATCHED));

        if (hasOpenHandoverSession)
        {
            throw new HttpException(
                StatusCodes.Status409Conflict,
                $"Phiếu yêu cầu {bloodRequest.RequestCode} đang có phiên bàn giao chưa hoàn tất. Vui lòng liên hệ Ngân hàng máu hủy phiên bàn giao trước.");
        }

        var oldStatus = bloodRequest.Status;
        var now = DateTime.UtcNow;

        var reservedAllocations = bloodRequest.Allocations
            .Where(a => a.Status == AllocationStatus.RESERVED)
            .ToList();

        var releasedBags = new List<BloodBag>();
        var lockedExpiredBags = new List<BloodBag>();
        foreach (var allocation in reservedAllocations)
        {
            allocation.Status = AllocationStatus.CANCELLED;

            if (allocation.Bag != null && allocation.Bag.Status == BagStatus.RESERVED)
            {
                if (allocation.Bag.ExpiredAt > now)
                {
                    allocation.Bag.Status = BagStatus.AVAILABLE;
                    releasedBags.Add(allocation.Bag);
                }
                else
                {
                    allocation.Bag.Status = BagStatus.LOCKED;
                    if (string.IsNullOrWhiteSpace(allocation.Bag.DiscardReason))
                    {
                        allocation.Bag.DiscardReason = "EXPIRED";
                    }
                    lockedExpiredBags.Add(allocation.Bag);
                }
            }
        }

        foreach (var item in bloodRequest.Items)
        {
            item.AllocatedUnits = 0;
        }

        bloodRequest.Status = RequestStatus.REJECTED;
        bloodRequest.RejectionReason = cancelReason;

        var auditLog = AuditLogHelper.CreateAuditLog(
            "blood_requests",
            bloodRequest.RequestId,
            ActionType.STATUS_CHANGE,
            new
            {
                status = oldStatus.ToString(),
                reservedAllocationCount = reservedAllocations.Count
            },
            new
            {
                status = bloodRequest.Status.ToString(),
                rejectionReason = bloodRequest.RejectionReason,
                cancelledByDoctor = true,
                cancelledAllocationIds = reservedAllocations.Select(a => a.AllocationId).ToList(),
                releasedBagIds = releasedBags.Select(b => b.BagId).ToList(),
                lockedExpiredBagIds = lockedExpiredBags.Select(b => b.BagId).ToList()
            },
            doctorId,
            $"Bác sĩ hủy phiếu yêu cầu máu {bloodRequest.RequestCode}. {cancelReason}. Hoàn trả kho {releasedBags.Count} túi máu" +
            (lockedExpiredBags.Count > 0 ? $" và khóa {lockedExpiredBags.Count} túi đã hết hạn" : "") + ".",
            ipAddress,
            now);

        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        foreach (var bag in releasedBags)
        {
            _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
                bag.BagId,
                BagStatus.RESERVED,
                BagStatus.AVAILABLE,
                doctorId,
                auditLog.LogId,
                $"Hoàn trả giữ chỗ do bác sĩ hủy phiếu {bloodRequest.RequestCode}",
                now,
                reasonCode: "REQUEST_CANCELLED_BY_DOCTOR"));
        }

        foreach (var bag in lockedExpiredBags)
        {
            _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
                bag.BagId,
                BagStatus.RESERVED,
                BagStatus.LOCKED,
                doctorId,
                auditLog.LogId,
                $"Khóa túi đã hết hạn khi bác sĩ hủy phiếu {bloodRequest.RequestCode}",
                now,
                reasonCode: "EXPIRED"));
        }

        if (releasedBags.Count > 0 || lockedExpiredBags.Count > 0)
        {
            await _context.SaveChangesAsync();
        }

        await transaction.CommitAsync();

        return new RejectBloodRequestResponse
        {
            RequestId = bloodRequest.RequestId,
            RequestCode = bloodRequest.RequestCode,
            Status = bloodRequest.Status,
            CurrentStep = BloodRequestMappings.ResolveCurrentStep(bloodRequest.Status),
            RejectionReason = bloodRequest.RejectionReason,
            ReleasedBagCount = releasedBags.Count,
            RejectedAt = now
        };
    }

    private async Task NotifyBloodRequestSubmittedAsync(
        Guid requestId,
        string requestCode,
        string patientName,
        UrgencyLevel urgencyLevel,
        Guid doctorId)
    {
        if (_notificationService == null)
        {
            return;
        }

        try
        {
            var isEmergency = urgencyLevel == UrgencyLevel.EMERGENCY;
            var deptName = await _context.Users
                .AsNoTracking()
                .Where(u => u.UserId == doctorId && u.Department != null)
                .Select(u => u.Department!.DepartmentName)
                .FirstOrDefaultAsync();

            var deptLabel = string.IsNullOrWhiteSpace(deptName) ? "Khoa Lâm sàng" : deptName;
            var urgencyLabel = urgencyLevel switch
            {
                UrgencyLevel.EMERGENCY => "TỐI KHẨN CẤP",
                UrgencyLevel.URGENT => "KHẨN",
                _ => "Kế hoạch"
            };

            var title = isEmergency
                ? $"[CẤP CỨU] Yêu cầu máu tối khẩn mới ({requestCode})"
                : $"Phiếu yêu cầu máu mới ({requestCode} - {urgencyLabel})";

            var content = $"{deptLabel} vừa gửi phiếu yêu cầu máu {requestCode} mức {urgencyLabel} cho người bệnh {patientName}. Vui lòng thẩm định và ưu tiên giữ chỗ túi máu.";

            await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                Title: title,
                Content: content,
                NotificationType: "BLOOD_REQUEST_SUBMITTED",
                SourceModule: "Clinical",
                PermissionCode: "BLOOD_REQUEST_APPROVE",
                ExcludeUserId: doctorId,
                SourceEventId: requestId,
                DeduplicationKeyPrefix: $"blood-request-submitted:{requestId}",
                ResourceType: "BLOOD_REQUEST",
                ResourceId: requestId,
                ActionPath: "/coordination/queue",
                Priority: isEmergency ? NotificationPriority.Critical : NotificationPriority.Normal,
                EnqueueEmail: isEmergency,
                EmailCategoryLabel: isEmergency ? "Yêu cầu máu Tối khẩn cấp" : "Yêu cầu máu mới",
                EmailCtaLabel: "Mở hàng đợi điều phối",
                RequiresAck: isEmergency));
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Không thể gửi thông báo phiếu yêu cầu máu mới {RequestCode}.", requestCode);
        }
    }

    private async Task<(Guid? PatientId, string PatientCode, string PatientName, string? Gender, DateOnly? DateOfBirth)>
        ResolvePatientSnapshotAsync(
            Guid? requestedPatientId,
            string fallbackPatientCode,
            string fallbackPatientName,
            string? requestedGender,
            DateOnly? requestedDob)
    {
        if (requestedPatientId.HasValue && requestedPatientId.Value != Guid.Empty)
        {
            var patient = await _context.Patients
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.PatientId == requestedPatientId.Value);

            if (patient == null)
            {
                throw new HttpException(StatusCodes.Status404NotFound,
                    $"Không tìm thấy hồ sơ bệnh nhân với mã #{requestedPatientId.Value}.");
            }

            return (
                patient.PatientId,
                patient.PatientCode,
                patient.FullName,
                requestedGender ?? patient.Gender,
                requestedDob ?? patient.DateOfBirth);
        }

        var matchedByCode = await _context.Patients
            .AsNoTracking()
            .FirstOrDefaultAsync(p => EF.Functions.ILike(p.PatientCode, fallbackPatientCode));

        if (matchedByCode != null)
        {
            return (
                matchedByCode.PatientId,
                matchedByCode.PatientCode,
                string.IsNullOrWhiteSpace(fallbackPatientName) ? matchedByCode.FullName : fallbackPatientName,
                requestedGender ?? matchedByCode.Gender,
                requestedDob ?? matchedByCode.DateOfBirth);
        }

        return (null, fallbackPatientCode, fallbackPatientName, requestedGender, requestedDob);
    }
}
