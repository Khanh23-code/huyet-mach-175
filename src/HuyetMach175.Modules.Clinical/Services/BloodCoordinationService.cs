using System.Linq.Expressions;
using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Clinical.BackgroundServices;
using HuyetMach175.Modules.Clinical.DTOs.BloodCoordination;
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

public class BloodCoordinationService : IBloodCoordinationService
{
    private readonly ApplicationDbContext _context;
    private readonly INotificationIngestionService? _notificationService;
    private readonly ILogger<BloodCoordinationService>? _logger;

    public BloodCoordinationService(
        ApplicationDbContext context,
        INotificationIngestionService? notificationService = null,
        ILogger<BloodCoordinationService>? logger = null)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<SupplyDemandResponse> GetSupplyDemandAsync(Guid componentTypeId)
    {
        if (componentTypeId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã loại chế phẩm máu (componentTypeId) không hợp lệ.");
        }

        var componentType = await _context.BloodComponentTypes
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ComponentTypeId == componentTypeId);

        if (componentType == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy loại chế phẩm máu với ID #{componentTypeId}.");
        }

        var now = DateTime.UtcNow;

        var stockByGroup = await _context.BloodBags
            .AsNoTracking()
            .Where(b => b.Status == BagStatus.AVAILABLE
                     && b.ComponentTypeId == componentTypeId
                     && b.ExpiredAt > now)
            .GroupBy(b => new { b.BloodType, b.RhFactor })
            .Select(g => new
            {
                g.Key.BloodType,
                g.Key.RhFactor,
                Count = g.Count(),
                VolumeMl = g.Sum(b => b.VolumeMl)
            })
            .ToListAsync();

        var demandByGroup = await _context.BloodRequestItems
            .AsNoTracking()
            .Where(i => i.ComponentTypeId == componentTypeId
                     && i.Request != null
                     && i.Request.Status == RequestStatus.PENDING
                     && i.Request.PatientBloodType.HasValue
                     && i.Request.PatientRh.HasValue
                     && !i.IsFulfilledWithinTolerance
                     && i.RequestedVolumeMl > i.AllocatedVolumeMl)
            .GroupBy(i => new { BloodType = i.Request!.PatientBloodType!.Value, RhFactor = i.Request.PatientRh!.Value })
            .Select(g => new
            {
                g.Key.BloodType,
                g.Key.RhFactor,
                VolumeMl = g.Sum(x => x.RequestedVolumeMl - x.AllocatedVolumeMl),
                Units = g.Sum(x => x.RequestedUnits > x.AllocatedUnits ? x.RequestedUnits - x.AllocatedUnits : 1)
            })
            .ToListAsync();

        var stockDict = stockByGroup.ToDictionary(x => (x.BloodType, x.RhFactor), x => (x.Count, x.VolumeMl));
        var demandDict = demandByGroup.ToDictionary(x => (x.BloodType, x.RhFactor), x => (x.Units, x.VolumeMl));

        var details = new List<SupplyDemandDetailDto>();
        var criticalShortages = new List<string>();
        var totalAvailableStock = 0;
        var totalPendingDemand = 0;
        var totalAvailableVolumeMl = 0;
        var totalPendingDemandVolumeMl = 0;

        foreach (var group in BloodCompatibilityRules.StandardBloodGroups)
        {
            var stockEntry = stockDict.GetValueOrDefault(group, (Count: 0, VolumeMl: 0));
            var demandEntry = demandDict.GetValueOrDefault(group, (Units: 0, VolumeMl: 0));
            var shortageUnits = Math.Max(0, demandEntry.Units - stockEntry.Count);
            var shortageVolumeMl = Math.Max(0, demandEntry.VolumeMl - stockEntry.VolumeMl);
            var isShortage = shortageVolumeMl > 0;
            var label = BloodCompatibilityRules.FormatBloodGroup(group.BloodType, group.RhFactor);

            totalAvailableStock += stockEntry.Count;
            totalPendingDemand += demandEntry.Units;
            totalAvailableVolumeMl += stockEntry.VolumeMl;
            totalPendingDemandVolumeMl += demandEntry.VolumeMl;

            if (isShortage)
            {
                criticalShortages.Add(label);
            }

            details.Add(new SupplyDemandDetailDto
            {
                BloodType = label,
                StockUnits = stockEntry.Count,
                DemandUnits = demandEntry.Units,
                StockVolumeMl = stockEntry.VolumeMl,
                DemandVolumeMl = demandEntry.VolumeMl,
                IsShortage = isShortage,
                ShortageUnits = shortageUnits,
                ShortageVolumeMl = shortageVolumeMl
            });
        }

        return new SupplyDemandResponse
        {
            ComponentTypeId = componentType.ComponentTypeId,
            ComponentCode = componentType.TypeCode,
            ComponentName = componentType.TypeName,
            TotalAvailableStock = totalAvailableStock,
            TotalPendingDemand = totalPendingDemand,
            TotalAvailableVolumeMl = totalAvailableVolumeMl,
            TotalPendingDemandVolumeMl = totalPendingDemandVolumeMl,
            CriticalShortages = criticalShortages,
            Details = details
        };
    }

    public async Task<PagedResult<CoordinationQueueItemDto>> GetCoordinationQueueAsync(BloodCoordinationQueueFilterDto filter)
    {
        BloodRequestProcessing.ValidatePagination(filter.PageNumber, filter.PageSize);

        var query = _context.BloodRequests
            .AsNoTracking()
            .Include(r => r.Doctor)
                .ThenInclude(d => d!.Department)
            .Include(r => r.Items)
                .ThenInclude(i => i.ComponentType)
            .Where(r => r.Status == RequestStatus.PENDING);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(r =>
                EF.Functions.ILike(r.RequestCode, $"%{kw}%") ||
                EF.Functions.ILike(r.PatientCode, $"%{kw}%") ||
                EF.Functions.ILike(r.PatientName, $"%{kw}%") ||
                (r.Doctor != null && r.Doctor.Department != null && EF.Functions.ILike(r.Doctor.Department.DepartmentName, $"%{kw}%")));
        }

        if (!string.IsNullOrWhiteSpace(filter.UrgencyLevel))
        {
            if (!Enum.TryParse<UrgencyLevel>(filter.UrgencyLevel.Trim(), true, out var parsedUrgency))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Mức độ khẩn cấp '{filter.UrgencyLevel}' không hợp lệ.");
            }
            query = query.Where(r => r.UrgencyLevel == parsedUrgency);
        }

        var totalCount = await query.CountAsync();

        var sortBy = filter.SortBy?.Trim().ToLowerInvariant();
        IOrderedQueryable<BloodRequest> orderedQuery = sortBy switch
        {
            "oldest" => query
                .OrderBy(r => r.CreatedAt)
                .ThenBy(r => r.RequestId),
            "urgency" => query
                .OrderBy(r => r.UrgencyLevel == UrgencyLevel.EMERGENCY ? 0 : r.UrgencyLevel == UrgencyLevel.URGENT ? 1 : 2)
                .ThenByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.RequestId),
            _ => query
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.RequestId)
        };

        var records = await orderedQuery
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        return new PagedResult<CoordinationQueueItemDto>
        {
            Items = records.Select(r => r.ToQueueItemDto()).ToList(),
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<List<AvailableBloodBagDto>> GetAvailableBagsForItemAsync(
        Guid requestId,
        Guid requestItemId,
        bool includeCompatible,
        bool allowEmergencyRhOverride = false)
    {
        if (requestId == Guid.Empty || requestItemId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu yêu cầu hoặc mã dòng chế phẩm không hợp lệ.");
        }

        var bloodRequest = await _context.BloodRequests
            .AsNoTracking()
            .Include(r => r.Items)
                .ThenInclude(i => i.ComponentType)
            .FirstOrDefaultAsync(r => r.RequestId == requestId);

        if (bloodRequest == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu yêu cầu máu với mã #{requestId}.");
        }

        if (bloodRequest.Status != RequestStatus.PENDING)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Phiếu yêu cầu {bloodRequest.RequestCode} đang ở trạng thái '{bloodRequest.Status}', không thể chọn giữ chỗ túi máu.");
        }

        var requestItem = bloodRequest.Items.FirstOrDefault(i => i.RequestItemId == requestItemId);
        if (requestItem == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy dòng y lệnh #{requestItemId} trong phiếu yêu cầu #{requestId}.");
        }

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(VietnamClock.ConvertUtcToVietnam(now));
        var isUnknownEmergency = !bloodRequest.PatientBloodType.HasValue || !bloodRequest.PatientRh.HasValue;
        var (targetBloodType, targetRh) = ResolveEffectivePatientBloodGroup(bloodRequest, requestItem.ComponentType);
        var isChildbearingFemale = BloodCompatibilityRules.IsChildbearingPotentialFemale(
            bloodRequest.PatientGender,
            bloodRequest.PatientDateOfBirth,
            today);
        var effectiveRhOverride =
            bloodRequest.UrgencyLevel == UrgencyLevel.EMERGENCY &&
            targetRh == RhFactor.NEGATIVE &&
            (allowEmergencyRhOverride || (isUnknownEmergency && includeCompatible && !isChildbearingFemale));

        var effectiveIncludeCompatible = includeCompatible || (isUnknownEmergency && effectiveRhOverride);

        var compatibleGroups = BloodCompatibilityRules.GetCompatibleDonorGroups(
            requestItem.ComponentType,
            targetBloodType,
            targetRh,
            effectiveIncludeCompatible,
            effectiveRhOverride);

        if (compatibleGroups.Count == 0)
        {
            return new List<AvailableBloodBagDto>();
        }

        var bloodGroupPredicate = BuildBloodGroupFilterExpression(compatibleGroups);

        var candidateBags = await _context.BloodBags
            .AsNoTracking()
            .Include(b => b.Location)
            .Where(b => b.Status == BagStatus.AVAILABLE
                     && b.ComponentTypeId == requestItem.ComponentTypeId
                     && b.ExpiredAt > now
                     && !_context.BloodAllocations.Any(a => a.BagId == b.BagId &&
                         (a.Status == AllocationStatus.RESERVED || a.Status == AllocationStatus.ISSUED)))
            .Where(bloodGroupPredicate)
            .OrderBy(b => b.ExpiredAt)
            .ThenBy(b => b.BagId)
            .ToListAsync();

        return candidateBags
            .Select(b => new
            {
                Bag = b,
                Eval = BloodCompatibilityRules.EvaluateCompatibility(
                    requestItem.ComponentType,
                    targetBloodType,
                    targetRh,
                    b.BloodType,
                    b.RhFactor,
                    effectiveRhOverride)
            })
            .Where(x => x.Eval.IsCompatible)
            .OrderBy(x => x.Eval.PriorityRank)
            .ThenBy(x => x.Bag.ExpiredAt)
            .ThenBy(x => x.Bag.BagId)
            .Select(x => x.Bag.ToAvailableBagDto(
                targetBloodType,
                targetRh,
                requestItem.ComponentType,
                effectiveRhOverride))
            .ToList();
    }

    private static Expression<Func<BloodBag, bool>> BuildBloodGroupFilterExpression(
        List<(BloodType BloodType, RhFactor RhFactor)> groups)
    {
        var param = Expression.Parameter(typeof(BloodBag), "b");
        var bloodTypeProp = Expression.Property(param, nameof(BloodBag.BloodType));
        var rhProp = Expression.Property(param, nameof(BloodBag.RhFactor));

        Expression? body = null;
        foreach (var (bloodType, rhFactor) in groups)
        {
            var match = Expression.AndAlso(
                Expression.Equal(bloodTypeProp, Expression.Constant(bloodType)),
                Expression.Equal(rhProp, Expression.Constant(rhFactor)));
            body = body == null ? match : Expression.OrElse(body, match);
        }

        return Expression.Lambda<Func<BloodBag, bool>>(body!, param);
    }

    public async Task<AllocateBloodBagsResponse> AllocateBagsAsync(Guid requestId, Guid requestItemId, AllocateBloodBagsRequest request, Guid userId, string? ipAddress)
    {
        await BloodRequestProcessing.EnsureActiveUserAsync(_context, userId, "Thông tin người thực hiện giữ chỗ không hợp lệ.");

        var distinctBagIds = ValidateAllocationInput(requestId, requestItemId, request.BagIds);
        var orderedBagIds = distinctBagIds.OrderBy(id => id).ToArray();

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // Khóa hàng theo thứ tự cố định (request -> request_item -> blood_bags) để chống giữ chỗ vượt RequestedUnits và deadlock.
        if (_context.Database.IsRelational())
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM blood_requests WHERE request_id = {requestId} FOR UPDATE");
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM blood_request_items WHERE request_item_id = {requestItemId} FOR UPDATE");
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM blood_bags WHERE bag_id = ANY({orderedBagIds}) ORDER BY bag_id FOR UPDATE");
        }

        var bloodRequest = await _context.BloodRequests
            .Include(r => r.Items)
                .ThenInclude(i => i.ComponentType)
            .FirstOrDefaultAsync(r => r.RequestId == requestId);

        if (bloodRequest == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu yêu cầu máu với mã #{requestId}.");
        }

        if (bloodRequest.Status != RequestStatus.PENDING)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Phiếu yêu cầu {bloodRequest.RequestCode} đang ở trạng thái '{bloodRequest.Status}', chỉ có thể giữ chỗ khi đang PENDING.");
        }

        var requestItem = bloodRequest.Items.FirstOrDefault(i => i.RequestItemId == requestItemId);
        if (requestItem == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy dòng y lệnh #{requestItemId} trong phiếu yêu cầu #{requestId}.");
        }

        var componentCode = requestItem.ComponentType?.TypeCode;
        var isAlreadyFulfilled = BloodVolumeAllocationPolicy.IsItemFulfilled(requestItem, componentCode);
        if (isAlreadyFulfilled && !(request.AllowEmergencyVolumeOverride && bloodRequest.UrgencyLevel == UrgencyLevel.EMERGENCY))
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Dòng y lệnh này đã được giữ chỗ đủ thể tích yêu cầu ({requestItem.AllocatedVolumeMl} / {requestItem.RequestedVolumeMl} ml).");
        }

        if (request.AllowEmergencyRhOverride)
        {
            if (bloodRequest.UrgencyLevel != UrgencyLevel.EMERGENCY)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    "Chỉ cho phép ngoại lệ truyền hồng cầu Rh(+) cho bệnh nhân Rh(-) đối với phiếu yêu cầu mức Cấp cứu (EMERGENCY).");
            }

            var overrideReason = request.EmergencyOverrideReason?.Trim();
            if (string.IsNullOrWhiteSpace(overrideReason) || overrideReason.Length < 5)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    "Bắt buộc nhập lý do & xác nhận bác sĩ (tối thiểu 5 ký tự) khi sử dụng ngoại lệ Rh(D) cấp cứu.");
            }
        }

        var now = DateTime.UtcNow;
        var (bags, bagWarnings) = await LoadAndValidateSelectedBagsAsync(
            distinctBagIds,
            bloodRequest,
            requestItem,
            now,
            request.AllowEmergencyRhOverride);

        var addedVolumeMl = bags.Sum(b => b.VolumeMl);
        var volumeEval = BloodVolumeAllocationPolicy.EvaluateAllocation(
            requestItem.RequestedVolumeMl,
            requestItem.AllocatedVolumeMl,
            bags.Select(b => b.VolumeMl).ToList(),
            componentCode,
            bloodRequest.UrgencyLevel);

        var varianceReason = request.VarianceReason?.Trim();
        var emergencyVolumeOverrideReason = request.EmergencyVolumeOverrideReason?.Trim();
        var usedEmergencyVolumeOverride = false;

        if (volumeEval.IsHardBlocked)
        {
            if (!request.AllowEmergencyVolumeOverride)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, volumeEval.Message);
            }

            if (bloodRequest.UrgencyLevel != UrgencyLevel.EMERGENCY)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    "Chỉ cho phép ngoại lệ vượt ngưỡng thể tích (Tầng 3) đối với phiếu yêu cầu mức Cấp cứu (EMERGENCY).");
            }

            if (string.IsNullOrWhiteSpace(emergencyVolumeOverrideReason) || emergencyVolumeOverrideReason.Length < 5)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    "Bắt buộc nhập lý do & xác nhận bác sĩ (tối thiểu 5 ký tự) khi sử dụng ngoại lệ vượt ngưỡng thể tích cấp cứu.");
            }

            usedEmergencyVolumeOverride = true;
        }
        else if (volumeEval.RequiresReason)
        {
            if (string.IsNullOrWhiteSpace(varianceReason) || varianceReason.Length < 3)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"{volumeEval.Message} Vui lòng chọn hoặc nhập lý do xác nhận (tối thiểu 3 ký tự).");
            }
        }

        if (request.MarkAsFulfilledWithinTolerance &&
            !volumeEval.CanConfirmWithinTolerance &&
            volumeEval.TotalAllocatedVolumeMl < requestItem.RequestedVolumeMl)
        {
            var minPercent = (int)Math.Round(volumeEval.MinFulfillmentRatio * 100m);
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Chỉ được chốt đủ theo quy cách túi kín khi tổng thể tích đạt tối thiểu {minPercent}% yêu cầu (hiện tại {volumeEval.TotalAllocatedVolumeMl} / {requestItem.RequestedVolumeMl} ml).");
        }

        var oldRequestStatus = bloodRequest.Status;
        var oldItemAllocatedUnits = requestItem.AllocatedUnits;
        var oldItemAllocatedVolumeMl = requestItem.AllocatedVolumeMl;
        var oldFulfilledWithinTolerance = requestItem.IsFulfilledWithinTolerance;

        var reservationExpiresAt = now.AddHours(ReservationExpirationWorker.DefaultReservationHours);

        foreach (var bag in bags)
        {
            bag.Status = BagStatus.RESERVED;
            _context.BloodAllocations.Add(new BloodAllocation
            {
                RequestId = requestId,
                BagId = bag.BagId,
                ReservedBy = userId,
                ReservedAt = now,
                ReservationExpiresAt = reservationExpiresAt,
                Status = AllocationStatus.RESERVED
            });
        }

        requestItem.AllocatedUnits += bags.Count;
        requestItem.AllocatedVolumeMl += addedVolumeMl;
        if (requestItem.AllocatedVolumeMl >= requestItem.RequestedVolumeMl)
        {
            requestItem.IsFulfilledWithinTolerance = false;
        }
        else if (request.MarkAsFulfilledWithinTolerance && volumeEval.CanConfirmWithinTolerance)
        {
            requestItem.IsFulfilledWithinTolerance = true;
        }

        if (bloodRequest.Items.All(i => BloodVolumeAllocationPolicy.IsItemFulfilled(i, i.ComponentType?.TypeCode)))
        {
            bloodRequest.Status = RequestStatus.READY;
        }

        var effectiveSeverityLabel = usedEmergencyVolumeOverride
            ? "EmergencyOverride"
            : volumeEval.Severity.ToString();

        var reasonFragments = new List<string>
        {
            $"Giữ chỗ {bags.Count} túi ({addedVolumeMl} ml, tổng {requestItem.AllocatedVolumeMl}/{requestItem.RequestedVolumeMl} ml) cho phiếu {bloodRequest.RequestCode}. Trạng thái phiếu: {bloodRequest.Status}."
        };
        if (requestItem.IsFulfilledWithinTolerance)
        {
            reasonFragments.Add("[Chốt đủ theo quy cách túi kín]");
        }
        if (!string.IsNullOrWhiteSpace(varianceReason))
        {
            reasonFragments.Add($"[Lý do chênh lệch thể tích: {varianceReason}]");
        }
        if (usedEmergencyVolumeOverride)
        {
            reasonFragments.Add($"[Ngoại lệ thể tích cấp cứu ({volumeEval.BlockCode}): {emergencyVolumeOverrideReason}]");
        }
        if (request.AllowEmergencyRhOverride)
        {
            reasonFragments.Add($"[Ngoại lệ Rh cấp cứu: {request.EmergencyOverrideReason?.Trim()}]");
        }

        var auditLog = new AuditLog
        {
            TableName = "blood_requests",
            RecordId = bloodRequest.RequestId,
            ActionType = ActionType.STATUS_CHANGE,
            OldState = JsonSerializer.Serialize(new
            {
                requestStatus = oldRequestStatus.ToString(),
                requestItemId = requestItem.RequestItemId,
                allocatedUnits = oldItemAllocatedUnits,
                allocatedVolumeMl = oldItemAllocatedVolumeMl,
                isFulfilledWithinTolerance = oldFulfilledWithinTolerance
            }),
            NewState = JsonSerializer.Serialize(new
            {
                requestStatus = bloodRequest.Status.ToString(),
                requestItemId = requestItem.RequestItemId,
                requestedVolumeMl = requestItem.RequestedVolumeMl,
                allocatedUnits = requestItem.AllocatedUnits,
                allocatedVolumeMl = requestItem.AllocatedVolumeMl,
                addedVolumeMl,
                isFulfilledWithinTolerance = requestItem.IsFulfilledWithinTolerance,
                volumeSeverity = effectiveSeverityLabel,
                deviationPercent = volumeEval.DeviationPercent,
                varianceReason,
                allowEmergencyVolumeOverride = usedEmergencyVolumeOverride,
                emergencyVolumeOverrideReason = usedEmergencyVolumeOverride ? emergencyVolumeOverrideReason : null,
                bagIds = bags.Select(b => b.BagId).ToList(),
                barcodes = bags.Select(b => b.Barcode).ToList(),
                bagVolumesMl = bags.Select(b => new { b.Barcode, b.VolumeMl }).ToList(),
                reservationExpiresAt,
                allowEmergencyRhOverride = request.AllowEmergencyRhOverride,
                emergencyOverrideReason = request.EmergencyOverrideReason?.Trim(),
                compatibilityWarnings = bagWarnings.Values.Where(w => !string.IsNullOrWhiteSpace(w)).Distinct().ToList()
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = AuditLogHelper.TruncateSafe(string.Join(" ", reasonFragments)),
            CreatedAt = now
        };

        _context.AuditLogs.Add(auditLog);

        try
        {
            await _context.SaveChangesAsync();

            foreach (var bag in bags)
            {
                bagWarnings.TryGetValue(bag.BagId, out var bagWarn);
                var statusNote = string.IsNullOrWhiteSpace(bagWarn)
                    ? $"Giữ chỗ ({bag.VolumeMl} ml) cho phiếu yêu cầu {bloodRequest.RequestCode}"
                    : $"Giữ chỗ ({bag.VolumeMl} ml) cho phiếu {bloodRequest.RequestCode} - {bagWarn}";
                _context.BloodBagStatusLogs.Add(new BloodBagStatusLog
                {
                    BagId = bag.BagId,
                    FromStatus = BagStatus.AVAILABLE,
                    ToStatus = BagStatus.RESERVED,
                    PerformedById = userId,
                    AuditLogId = auditLog.LogId,
                    Notes = AuditLogHelper.TruncateSafe(statusNote),
                    CreatedAt = now
                });
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            throw new HttpException(StatusCodes.Status409Conflict,
                "Túi máu hoặc phiếu yêu cầu vừa được cập nhật đồng thời bởi người khác. Vui lòng tải lại dữ liệu và thử lại.");
        }
        catch (DbUpdateException ex) when (PostgresExceptionHelper.IsUniqueViolation(ex, "uq_active_allocation_per_bag"))
        {
            await transaction.RollbackAsync();
            throw new HttpException(StatusCodes.Status409Conflict,
                "Một hoặc nhiều túi máu vừa được giữ chỗ cho phiếu yêu cầu khác. Vui lòng chọn lại túi máu.");
        }
        catch (DbUpdateException ex) when (PostgresExceptionHelper.IsCheckViolation(ex, "ck_blood_request_items_volume_valid"))
        {
            await transaction.RollbackAsync();
            throw new HttpException(StatusCodes.Status409Conflict,
                "Dữ liệu thể tích giữ chỗ không hợp lệ do có thao tác đồng thời. Vui lòng tải lại và thử lại.");
        }

        if (_notificationService != null)
        {
            // Nhịp 1: Báo phòng Xét nghiệm có túi giữ chỗ mới cần làm phản ứng chéo (hoặc theo dõi hồi cứu với ca tối khẩn)
            try
            {
                var barcodesText = string.Join(", ", bags.Select(b => b.Barcode));
                var isBypass = bloodRequest.IssuanceMode == IssuanceMode.EMERGENCY_BYPASS;
                var labTitle = isBypass
                    ? $"Phiếu tối khẩn {bloodRequest.RequestCode} vừa giữ chỗ - cần theo dõi hòa hợp hồi cứu"
                    : $"Có {bags.Count} túi máu giữ chỗ cần làm phản ứng chéo ({bloodRequest.RequestCode})";
                var labContent = isBypass
                    ? $"KTV Kho vừa giữ chỗ {bags.Count} túi máu ({barcodesText} - {addedVolumeMl} ml) cho ca Tối khẩn {bloodRequest.PatientName} ({bloodRequest.RequestCode}). Vui lòng tiếp nhận mẫu bệnh nhân và thực hiện phản ứng chéo hồi cứu ngay khi có mẫu."
                    : $"KTV Kho vừa giữ chỗ {bags.Count} túi máu ({barcodesText} - {addedVolumeMl} ml) cho người bệnh {bloodRequest.PatientName} ({bloodRequest.RequestCode} - {BloodRequestMappings.FormatIssuanceModeText(bloodRequest.IssuanceMode)}). Vui lòng thực hiện xét nghiệm hòa hợp trước khi xuất kho.";

                await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: labTitle,
                    Content: labContent,
                    NotificationType: "CROSSMATCH_REQUIRED",
                    SourceModule: "Clinical",
                    PermissionCode: "LAB_EDIT",
                    ExcludeUserId: userId,
                    SourceEventId: bloodRequest.RequestId,
                    DeduplicationKeyPrefix: $"crossmatch-required:{bloodRequest.RequestId}:{now:yyyyMMddHHmmss}",
                    ResourceType: "BLOOD_REQUEST",
                    ResourceId: bloodRequest.RequestId,
                    ActionPath: "/inventory/crossmatch",
                    Priority: NotificationPriority.Normal,
                    RequiresAck: false));
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Không thể gửi thông báo yêu cầu phản ứng chéo cho phiếu {RequestCode}.", bloodRequest.RequestCode);
            }

            // Chỉ báo sớm cho Lâm sàng khi phiếu là Tối khẩn cấp ngay (không cần đợi phản ứng chéo).
            // Với phiếu Thường quy / Khẩn chờ AHG, Lâm sàng sẽ nhận thông báo ở Nhịp 2 sau khi Phòng Xét nghiệm xác nhận đạt hòa hợp.
            if (bloodRequest.Status == RequestStatus.READY && bloodRequest.IssuanceMode == IssuanceMode.EMERGENCY_BYPASS)
            {
                try
                {
                    Guid? departmentId = null;
                    if (bloodRequest.DoctorId.HasValue && bloodRequest.DoctorId.Value != Guid.Empty)
                    {
                        departmentId = await _context.Users
                            .AsNoTracking()
                            .Where(u => u.UserId == bloodRequest.DoctorId.Value)
                            .Select(u => (Guid?)u.DepartmentId)
                            .FirstOrDefaultAsync();
                    }

                    await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                        Title: $"Phiếu tối khẩn {bloodRequest.RequestCode} đã giữ chỗ đủ máu - sẵn sàng bàn giao ngay",
                        Content: $"Ngân hàng máu đã chuẩn bị đủ chế phẩm ({bloodRequest.Items.Sum(i => i.AllocatedVolumeMl)} ml / {bloodRequest.Items.Sum(i => i.AllocatedUnits)} túi) cho ca Tối khẩn {bloodRequest.PatientName} ({bloodRequest.RequestCode}, chưa hòa hợp). Khoa lâm sàng chuẩn bị tiếp nhận ngay khi Ngân hàng máu mở lô xuất.",
                        NotificationType: "BLOOD_REQUEST_READY",
                        SourceModule: "Clinical",
                        UserIds: bloodRequest.DoctorId.HasValue && bloodRequest.DoctorId.Value != Guid.Empty
                            ? new[] { bloodRequest.DoctorId.Value }
                            : null,
                        PermissionCode: "BLOOD_HANDOVER_EDIT",
                        DepartmentId: departmentId,
                        SourceEventId: bloodRequest.RequestId,
                        DeduplicationKeyPrefix: $"blood-request-ready:{bloodRequest.RequestId}",
                        ResourceType: "BLOOD_REQUEST",
                        ResourceId: bloodRequest.RequestId,
                        ActionPath: "/clinical/requests",
                        Priority: NotificationPriority.Normal,
                        RequiresAck: false));
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Không thể gửi thông báo phiếu tối khẩn sẵn sàng {RequestCode}.", bloodRequest.RequestCode);
                }
            }
        }

        return new AllocateBloodBagsResponse
        {
            RequestId = bloodRequest.RequestId,
            RequestCode = bloodRequest.RequestCode,
            RequestItemId = requestItem.RequestItemId,
            AllocatedCount = bags.Count,
            AllocatedVolumeMl = addedVolumeMl,
            ItemAllocatedUnits = requestItem.AllocatedUnits,
            ItemRequestedUnits = requestItem.RequestedUnits,
            ItemAllocatedVolumeMl = requestItem.AllocatedVolumeMl,
            ItemRequestedVolumeMl = requestItem.RequestedVolumeMl,
            ItemIsFulfilledWithinTolerance = requestItem.IsFulfilledWithinTolerance,
            VolumeSeverity = effectiveSeverityLabel,
            DeviationPercent = volumeEval.DeviationPercent,
            VolumeNote = volumeEval.Message,
            RequestStatus = bloodRequest.Status,
            CurrentStep = BloodRequestMappings.ResolveCurrentStep(bloodRequest.Status),
            AllocatedBags = bags
                .OrderBy(b => b.ExpiredAt)
                .Select(b => b.ToAllocatedBagSummaryDto(bloodRequest.PatientBloodType, bloodRequest.PatientRh))
                .ToList()
        };
    }

    private static List<Guid> ValidateAllocationInput(Guid requestId, Guid requestItemId, List<Guid>? bagIds)
    {
        if (requestId == Guid.Empty || requestItemId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu yêu cầu hoặc mã dòng chế phẩm không hợp lệ.");
        }

        if (bagIds == null || bagIds.Count == 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vui lòng chọn ít nhất 1 túi máu để giữ chỗ.");
        }

        if (bagIds.Any(id => id == Guid.Empty))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Danh sách ID túi máu chứa giá trị không hợp lệ.");
        }

        var distinctBagIds = bagIds.Distinct().ToList();
        if (distinctBagIds.Count != bagIds.Count)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Danh sách ID túi máu không được chứa mã trùng lặp.");
        }

        return distinctBagIds;
    }

    private async Task<(List<BloodBag> Bags, Dictionary<Guid, string?> Warnings)> LoadAndValidateSelectedBagsAsync(
        List<Guid> distinctBagIds,
        BloodRequest bloodRequest,
        BloodRequestItem requestItem,
        DateTime now,
        bool allowEmergencyRhOverride)
    {
        var bags = await _context.BloodBags
            .Where(b => distinctBagIds.Contains(b.BagId))
            .ToListAsync();

        var foundIds = bags.Select(b => b.BagId).ToHashSet();
        var missingIds = distinctBagIds.Where(id => !foundIds.Contains(id)).ToList();
        if (missingIds.Count > 0)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy các túi máu với ID: {string.Join(", ", missingIds)}.");
        }

        var warnings = new Dictionary<Guid, string?>();

        var today = DateOnly.FromDateTime(VietnamClock.ConvertUtcToVietnam(now));
        var isUnknownEmergency = !bloodRequest.PatientBloodType.HasValue || !bloodRequest.PatientRh.HasValue;
        var isChildbearingFemale = BloodCompatibilityRules.IsChildbearingPotentialFemale(
            bloodRequest.PatientGender,
            bloodRequest.PatientDateOfBirth,
            today);
        var (targetBloodType, targetRh) = ResolveEffectivePatientBloodGroup(bloodRequest, requestItem.ComponentType);
        var effectiveRhOverride =
            allowEmergencyRhOverride ||
            (isUnknownEmergency && bloodRequest.UrgencyLevel == UrgencyLevel.EMERGENCY && !isChildbearingFemale);

        foreach (var bag in bags)
        {
            if (bag.ComponentTypeId != requestItem.ComponentTypeId)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu {bag.Barcode} không khớp loại chế phẩm của y lệnh.");
            }

            var eval = BloodCompatibilityRules.EvaluateCompatibility(
                requestItem.ComponentType,
                targetBloodType,
                targetRh,
                bag.BloodType,
                bag.RhFactor,
                effectiveRhOverride);

            if (!eval.IsCompatible)
            {
                var bagGroup = BloodCompatibilityRules.FormatBloodGroup(bag.BloodType, bag.RhFactor);
                var patientGroup = BloodCompatibilityRules.FormatBloodGroup(bloodRequest.PatientBloodType, bloodRequest.PatientRh);
                throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu {bag.Barcode} (nhóm {bagGroup}) không tương thích miễn dịch với người bệnh (nhóm {patientGroup}).");
            }

            if (!string.IsNullOrWhiteSpace(eval.Warning))
            {
                warnings[bag.BagId] = eval.Warning;
            }
        }

        var activeAllocations = await _context.BloodAllocations
            .AsNoTracking()
            .Include(a => a.Request)
            .Include(a => a.Bag)
            .Where(a => distinctBagIds.Contains(a.BagId) &&
                       (a.Status == AllocationStatus.RESERVED || a.Status == AllocationStatus.ISSUED))
            .ToListAsync();

        if (activeAllocations.Count > 0)
        {
            var sameRequestBags = activeAllocations
                .Where(a => a.RequestId == bloodRequest.RequestId)
                .Select(a => a.Bag?.Barcode ?? a.BagId.ToString())
                .Distinct()
                .ToList();

            if (sameRequestBags.Count > 0)
            {
                throw new HttpException(StatusCodes.Status409Conflict, $"Các túi máu sau đã được giữ chỗ hoặc cấp phát cho chính phiếu {bloodRequest.RequestCode}: {string.Join(", ", sameRequestBags)}.");
            }

            var otherDetails = activeAllocations
                .Select(a => $"{a.Bag?.Barcode ?? a.BagId.ToString()} ({a.Request?.RequestCode ?? $"#{a.RequestId}"})")
                .Distinct()
                .ToList();

            throw new HttpException(StatusCodes.Status409Conflict, $"Các túi máu sau đã được giữ chỗ hoặc cấp phát cho phiếu khác: {string.Join(", ", otherDetails)}.");
        }

        foreach (var bag in bags)
        {
            if (bag.Status != BagStatus.AVAILABLE)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu {bag.Barcode} đang ở trạng thái '{bag.Status}', chỉ túi máu 'AVAILABLE' mới có thể giữ chỗ.");
            }

            if (bag.ExpiredAt <= now)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu {bag.Barcode} đã hết hạn sử dụng.");
            }
        }

        return (bags, warnings);
    }

    private static (BloodType BloodType, RhFactor RhFactor) ResolveEffectivePatientBloodGroup(
        BloodRequest bloodRequest,
        BloodComponentType? componentType)
    {
        if (bloodRequest.PatientBloodType.HasValue && bloodRequest.PatientRh.HasValue)
        {
            return (bloodRequest.PatientBloodType.Value, bloodRequest.PatientRh.Value);
        }

        if (bloodRequest.UrgencyLevel == UrgencyLevel.EMERGENCY)
        {
            return BloodCompatibilityRules.ResolveUnknownEmergencyTargetGroup(componentType);
        }

        throw new HttpException(StatusCodes.Status400BadRequest,
            $"Phiếu yêu cầu {bloodRequest.RequestCode} chưa có đầy đủ nhóm máu người bệnh.");
    }
}
