using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Clinical.DTOs.BloodReturns;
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

public class BloodReturnsService : IBloodReturnsService
{
    private readonly ApplicationDbContext _context;
    private readonly INotificationIngestionService? _notificationService;
    private readonly ILogger<BloodReturnsService>? _logger;

    public BloodReturnsService(
        ApplicationDbContext context,
        INotificationIngestionService? notificationService = null,
        ILogger<BloodReturnsService>? logger = null)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<CreateBloodReturnResponse> CreateBloodReturnAsync(CreateBloodReturnRequest request, Guid userId, string? ipAddress)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin người lập phiếu hoàn trả không hợp lệ.");
        var (returnReason, _) = BloodReturnProcessing.ValidateCreateReturnInput(request);

        return await PostgresExceptionHelper.ExecuteWithUniqueRetryAsync(
            _context,
            async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                var allocation = await _context.BloodAllocations
                    .Include(a => a.Bag)
                        .ThenInclude(b => b!.ComponentType)
            .Include(a => a.BloodReturns)
            .Include(a => a.Request)
                .ThenInclude(r => r!.Doctor)
            .FirstOrDefaultAsync(a => a.AllocationId == request.AllocationId);

        BloodReturnProcessing.ValidateAllocationForReturn(allocation, request.AllocationId, currentUser);

        var now = DateTime.UtcNow;
        var bag = allocation!.Bag!;
        var oldBagStatus = bag.Status;
        var previousRestockCount = await BloodReturnProcessing.CountPreviousRestocksAsync(_context, bag.BagId);
        var failedChecklistFlags = BloodReturnProcessing.GetFailedCreateChecklistCriteria(request.Checklist, bag.ComponentType);
        failedChecklistFlags.AddRange(BloodReturnProcessing.EvaluateRestockEligibility(bag, previousRestockCount, now));
        var isEligibleForRestockEvaluation = failedChecklistFlags.Count == 0;
        var returnCode = await BloodReturnProcessing.GenerateReturnCodeAsync(_context, now);

        var bloodReturn = new BloodReturn
        {
            ReturnCode = returnCode,
            AllocationId = allocation.AllocationId,
            ReturnedBy = userId,
            ReceivedBy = userId,
            ReturnReason = returnReason,
            Qualified = false,
            FinalAction = ReturnFinalAction.PENDING_INSPECTION,
            ProcessedAt = now
        };

        bag.Status = BagStatus.LOCKED;

        _context.BloodReturns.Add(bloodReturn);
        await _context.SaveChangesAsync();

        var changeReason = isEligibleForRestockEvaluation
            ? $"Lâm sàng lập phiếu hoàn trả {bloodReturn.ReturnCode} cho túi máu {bag.Barcode} ({bag.VolumeMl} ml)."
            : $"Lâm sàng lập phiếu hoàn trả {bloodReturn.ReturnCode} cho túi máu {bag.Barcode} ({bag.VolumeMl} ml) (Cảnh báo không đạt điều kiện tái nhập: {string.Join("; ", failedChecklistFlags)}).";

        var auditLog = BloodHandoverProcessing.BuildAuditLog(
            "blood_returns",
            bloodReturn.ReturnId,
            ActionType.INSERT,
            new { bagId = bag.BagId, bagStatus = oldBagStatus.ToString() },
            new
            {
                returnId = bloodReturn.ReturnId,
                returnCode = bloodReturn.ReturnCode,
                allocationId = allocation.AllocationId,
                bagId = bag.BagId,
                barcode = bag.Barcode,
                volumeMl = bag.VolumeMl,
                bagStatus = bag.Status.ToString(),
                finalAction = bloodReturn.FinalAction.ToString(),
                qualified = bloodReturn.Qualified,
                returnReason,
                isEligibleForRestockEvaluation,
                failedChecklistFlags,
                checklist = request.Checklist
            },
            userId,
            ipAddress,
            BloodReturnProcessing.Truncate255(changeReason),
            now);

        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        var statusNote = isEligibleForRestockEvaluation
            ? $"Phong tỏa túi máu do lập phiếu hoàn trả {bloodReturn.ReturnCode}: {returnReason}"
            : $"Phong tỏa túi máu do lập phiếu hoàn trả {bloodReturn.ReturnCode} [Cảnh báo tiêu hủy bắt buộc: {string.Join("; ", failedChecklistFlags)}]: {returnReason}";

        _context.BloodBagStatusLogs.Add(new BloodBagStatusLog
        {
            BagId = bag.BagId,
            FromStatus = BagStatus.ISSUED,
            ToStatus = BagStatus.LOCKED,
            PerformedById = userId,
            AuditLogId = auditLog.LogId,
            Notes = BloodReturnProcessing.Truncate255(statusNote),
            CreatedAt = now
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        var createdResponse = bloodReturn.ToCreateResponse(allocation, currentUser, isEligibleForRestockEvaluation, failedChecklistFlags);

        if (_notificationService != null)
        {
            try
            {
                await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: $"Phiếu hoàn trả {bloodReturn.ReturnCode} chờ kiểm định kho",
                    Content: $"Khoa lâm sàng vừa lập phiếu hoàn trả {bloodReturn.ReturnCode} cho túi máu {bag.Barcode}. Vui lòng tiếp nhận và kiểm định dây chuyền lạnh trong giới hạn 30 phút.",
                    NotificationType: "BLOOD_RETURN_CREATED",
                    SourceModule: "Clinical",
                    PermissionCode: "BLOOD_RETURN_APPROVE",
                    ExcludeUserId: userId,
                    SourceEventId: bloodReturn.ReturnId,
                    DeduplicationKeyPrefix: $"blood-return-created:{bloodReturn.ReturnId}",
                    ResourceType: "BLOOD_RETURN",
                    ResourceId: bloodReturn.ReturnId,
                    ActionPath: $"/inventory/returns/{Uri.EscapeDataString(bag.Barcode)}",
                    Priority: NotificationPriority.Normal,
                    RequiresAck: false));
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Không thể gửi thông báo phiếu hoàn trả {ReturnCode}.", bloodReturn.ReturnCode);
            }
        }

        return createdResponse;
            },
            "Không thể sinh mã phiếu hoàn trả máu do có nhiều yêu cầu đồng thời. Vui lòng thử lại.");
    }

    public async Task<ReturnBatchDto> CreateAndDispatchReturnBatchAsync(
        CreateAndDispatchReturnBatchRequest request,
        Guid userId,
        string? ipAddress)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(
            _context,
            userId,
            "Thông tin người đóng lô hoàn trả không hợp lệ.");

        if (request.DepartmentId.HasValue && request.DepartmentId.Value == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã khoa lâm sàng (departmentId) không hợp lệ.");
        }

        var targetDepartmentId = request.DepartmentId ?? currentUser.DepartmentId;
        var department = await _context.Departments
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.DepartmentId == targetDepartmentId);

        if (department == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy khoa/phòng ban với ID {targetDepartmentId}.");
        }

        var hasCrossDepartmentAccess = await BloodRequestProcessing.HasHospitalWideClinicalAccessAsync(
            _context,
            userId,
            "BLOOD_RETURN_APPROVE");

        if (!hasCrossDepartmentAccess && targetDepartmentId != currentUser.DepartmentId)
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Bạn chỉ có quyền đóng lô hoàn trả cho khoa của mình.");
        }

        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        if (notes != null && notes.Length > 500)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Ghi chú lô hoàn trả tối đa 500 ký tự.");
        }

        if (request.Items == null || request.Items.Count == 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lô hoàn trả phải có ít nhất 1 túi máu.");
        }

        var normalizedItems = new List<(string BagCode, string ReturnReason, BloodReturnChecklistDto? Checklist)>(request.Items.Count);
        foreach (var item in request.Items)
        {
            var bagCode = item.BagCode?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(bagCode))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Mã barcode túi máu (bagCode) không được để trống.");
            }

            var returnReason = item.ReturnReason?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(returnReason))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Lý do hoàn trả cho túi máu '{bagCode}' không được để trống.");
            }

            if (returnReason.Length > 255)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Lý do hoàn trả cho túi máu '{bagCode}' tối đa 255 ký tự.");
            }

            normalizedItems.Add((bagCode, returnReason, item.Checklist));
        }

        var duplicateBagCodes = normalizedItems
            .GroupBy(i => i.BagCode, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicateBagCodes.Count > 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Danh sách túi hoàn trả bị trùng mã barcode: {string.Join(", ", duplicateBagCodes)}.");
        }

        var (createdBatchId, createdAt) = await PostgresExceptionHelper.ExecuteWithUniqueRetryAsync(
            _context,
            async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                var loweredBarcodes = normalizedItems.Select(i => i.BagCode.ToLowerInvariant()).ToList();
        var bags = await _context.BloodBags
            .Include(b => b.ComponentType)
            .Where(b => loweredBarcodes.Contains(b.Barcode.ToLower()))
            .ToListAsync();

        var bagByBarcode = bags.ToDictionary(b => b.Barcode, StringComparer.OrdinalIgnoreCase);
        var missingBarcodes = normalizedItems
            .Select(i => i.BagCode)
            .Where(code => !bagByBarcode.ContainsKey(code))
            .ToList();

        if (missingBarcodes.Count > 0)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy túi máu với mã barcode: {string.Join(", ", missingBarcodes)}.");
        }

        var bagIds = bags.Select(b => b.BagId).ToList();
        var allocations = await _context.BloodAllocations
            .Include(a => a.BloodReturns)
            .Include(a => a.Request)
                .ThenInclude(r => r!.Doctor)
                    .ThenInclude(d => d!.Department)
            .Where(a =>
                bagIds.Contains(a.BagId) &&
                (a.Status == AllocationStatus.ISSUED || a.Status == AllocationStatus.COMPLETED))
            .OrderByDescending(a => a.AllocationId)
            .ToListAsync();

        var latestAllocationByBagId = allocations
            .GroupBy(a => a.BagId)
            .ToDictionary(g => g.Key, g => g.First());

        var validatedEntries = new List<(BloodBag Bag, BloodAllocation Allocation, string ReturnReason, BloodReturnChecklistDto? Checklist)>(normalizedItems.Count);
        foreach (var item in normalizedItems)
        {
            var bag = bagByBarcode[item.BagCode];
            if (!latestAllocationByBagId.TryGetValue(bag.BagId, out var allocation) || allocation.Request == null)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu {bag.Barcode} không có lượt cấp phát/xuất kho hợp lệ để hoàn trả.");
            }

            if (allocation.Request.Doctor == null || allocation.Request.Doctor.DepartmentId != targetDepartmentId)
            {
                var actualDepartmentName = allocation.Request.Doctor?.Department?.DepartmentName ?? "khác";
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Túi máu {bag.Barcode} thuộc khoa '{actualDepartmentName}', không thuộc khoa '{department.DepartmentName}'.");
            }

            var activeReturn = allocation.BloodReturns
                .FirstOrDefault(r => r.FinalAction != ReturnFinalAction.CANCELLED);

            if (activeReturn != null)
            {
                var returnLabel = !string.IsNullOrWhiteSpace(activeReturn.ReturnCode)
                    ? activeReturn.ReturnCode
                    : activeReturn.ReturnId.ToString();
                throw new HttpException(StatusCodes.Status409Conflict,
                    $"Túi máu {bag.Barcode} đã được lập phiếu hoàn trả trước đó ({returnLabel}).");
            }

            if (bag.Status == BagStatus.TRANSFUSED)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Túi máu {bag.Barcode} đã được xác nhận truyền cho người bệnh (TRANSFUSED), không thể hoàn trả.");
            }

            if (bag.Status != BagStatus.ISSUED)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Túi máu {bag.Barcode} đang ở trạng thái '{bag.Status}', chỉ có thể hoàn trả túi đang xuất kho tại khoa lâm sàng (ISSUED).");
            }

            validatedEntries.Add((bag, allocation, item.ReturnReason, item.Checklist));
        }

        var now = DateTime.UtcNow;
        var restockCounts = await BloodReturnProcessing.CountPreviousRestocksByBagIdsAsync(_context, bagIds);
        var batchCode = await BloodReturnProcessing.GenerateReturnBatchCodeAsync(_context, now);
        var returnCodes = await BloodReturnProcessing.GenerateReturnCodesAsync(_context, now, validatedEntries.Count);

        var batch = new BloodReturnBatch
        {
            BatchCode = batchCode,
            DepartmentId = targetDepartmentId,
            Status = ReturnBatchStatus.DISPATCHED,
            CreatedByUserId = userId,
            CreatedAt = now,
            DispatchedByUserId = userId,
            DispatchedAt = now,
            Notes = notes
        };

        _context.BloodReturnBatches.Add(batch);

        var createdEntries = new List<(BloodReturn Return, BloodBag Bag, BloodAllocation Allocation, BagStatus OldStatus, bool IsEligible, List<string> Warnings, BloodReturnChecklistDto? Checklist)>(validatedEntries.Count);

        for (var i = 0; i < validatedEntries.Count; i++)
        {
            var (bag, allocation, returnReason, checklist) = validatedEntries[i];
            var oldBagStatus = bag.Status;
            var prevRestockCount = restockCounts.GetValueOrDefault(bag.BagId, 0);

            var failedFlags = checklist != null
                ? BloodReturnProcessing.GetFailedCreateChecklistCriteria(checklist, bag.ComponentType)
                : new List<string>();
            failedFlags.AddRange(BloodReturnProcessing.EvaluateRestockEligibility(bag, prevRestockCount, now));

            var isEligible = failedFlags.Count == 0;

            var bloodReturn = new BloodReturn
            {
                ReturnCode = returnCodes[i],
                BloodReturnBatch = batch,
                AllocationId = allocation.AllocationId,
                ReturnedBy = userId,
                ReceivedBy = userId,
                ReturnReason = returnReason,
                Qualified = false,
                FinalAction = ReturnFinalAction.PENDING_INSPECTION,
                ProcessedAt = now
            };

            bag.Status = BagStatus.LOCKED;

            _context.BloodReturns.Add(bloodReturn);
            createdEntries.Add((bloodReturn, bag, allocation, oldBagStatus, isEligible, failedFlags, checklist));
        }

        await _context.SaveChangesAsync();

        var batchTotalVolumeMl = createdEntries.Sum(e => e.Bag.VolumeMl);
        var batchAuditLog = BloodHandoverProcessing.BuildAuditLog(
            "blood_return_batches",
            batch.Id,
            ActionType.INSERT,
            null,
            new
            {
                batchId = batch.Id,
                batchCode = batch.BatchCode,
                departmentId = batch.DepartmentId,
                departmentName = department.DepartmentName,
                status = batch.Status.ToString(),
                dispatchedByUserId = batch.DispatchedByUserId,
                dispatchedAt = batch.DispatchedAt,
                notes = batch.Notes,
                itemCount = createdEntries.Count,
                totalVolumeMl = batchTotalVolumeMl,
                bagBarcodes = createdEntries.Select(e => e.Bag.Barcode).ToList()
            },
            userId,
            ipAddress,
            BloodReturnProcessing.Truncate255($"Khoa {department.DepartmentName} đóng và xuất lô hoàn trả {batch.BatchCode} gồm {createdEntries.Count} túi máu ({batchTotalVolumeMl} ml)."),
            now);

        _context.AuditLogs.Add(batchAuditLog);

        var returnAuditPairs = new List<(BloodReturn Return, BloodBag Bag, AuditLog AuditLog, bool IsEligible, List<string> Warnings)>(createdEntries.Count);
        foreach (var entry in createdEntries)
        {
            var reasonText = entry.IsEligible
                ? $"Lâm sàng lập phiếu hoàn trả {entry.Return.ReturnCode} (lô {batch.BatchCode}) cho túi máu {entry.Bag.Barcode} ({entry.Bag.VolumeMl} ml)."
                : $"Lâm sàng lập phiếu hoàn trả {entry.Return.ReturnCode} (lô {batch.BatchCode}) cho túi máu {entry.Bag.Barcode} ({entry.Bag.VolumeMl} ml) (Cảnh báo: {string.Join("; ", entry.Warnings)}).";

            var itemAuditLog = BloodHandoverProcessing.BuildAuditLog(
                "blood_returns",
                entry.Return.ReturnId,
                ActionType.INSERT,
                new { bagId = entry.Bag.BagId, bagStatus = entry.OldStatus.ToString() },
                new
                {
                    returnId = entry.Return.ReturnId,
                    returnCode = entry.Return.ReturnCode,
                    bloodReturnBatchId = batch.Id,
                    batchCode = batch.BatchCode,
                    allocationId = entry.Allocation.AllocationId,
                    bagId = entry.Bag.BagId,
                    barcode = entry.Bag.Barcode,
                    volumeMl = entry.Bag.VolumeMl,
                    bagStatus = entry.Bag.Status.ToString(),
                    finalAction = entry.Return.FinalAction.ToString(),
                    qualified = entry.Return.Qualified,
                    returnReason = entry.Return.ReturnReason,
                    isEligibleForRestockEvaluation = entry.IsEligible,
                    failedChecklistFlags = entry.Warnings,
                    checklist = entry.Checklist
                },
                userId,
                ipAddress,
                BloodReturnProcessing.Truncate255(reasonText),
                now);

            _context.AuditLogs.Add(itemAuditLog);
            returnAuditPairs.Add((entry.Return, entry.Bag, itemAuditLog, entry.IsEligible, entry.Warnings));
        }

        await _context.SaveChangesAsync();

        foreach (var pair in returnAuditPairs)
        {
            var statusNote = pair.IsEligible
                ? $"Phong tỏa túi máu theo lô hoàn trả {batch.BatchCode} ({pair.Return.ReturnCode}): {pair.Return.ReturnReason}"
                : $"Phong tỏa túi máu theo lô hoàn trả {batch.BatchCode} ({pair.Return.ReturnCode}) [Cảnh báo tiêu hủy: {string.Join("; ", pair.Warnings)}]: {pair.Return.ReturnReason}";

            _context.BloodBagStatusLogs.Add(new BloodBagStatusLog
            {
                BagId = pair.Bag.BagId,
                FromStatus = BagStatus.ISSUED,
                ToStatus = BagStatus.LOCKED,
                PerformedById = userId,
                AuditLogId = pair.AuditLog.LogId,
                Notes = BloodReturnProcessing.Truncate255(statusNote),
                CreatedAt = now
            });
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return (batch.Id, now);
            },
            "Không thể sinh mã lô hoặc phiếu hoàn trả máu do có nhiều yêu cầu đồng thời. Vui lòng thử lại.");

        var batchDto = await LoadReturnBatchDtoAsync(createdBatchId, createdAt);

        if (_notificationService != null)
        {
            try
            {
                await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: $"Lô hoàn trả {batchDto.BatchCode} ({batchDto.TotalItems} túi) chờ tiếp nhận",
                    Content: $"Khoa lâm sàng vừa đóng và gửi lô hoàn trả {batchDto.BatchCode} gồm {batchDto.TotalItems} túi máu. Vui lòng quét tiếp nhận và kiểm định dây chuyền lạnh kịp thời.",
                    NotificationType: "BLOOD_RETURN_CREATED",
                    SourceModule: "Clinical",
                    PermissionCode: "BLOOD_RETURN_APPROVE",
                    ExcludeUserId: userId,
                    SourceEventId: createdBatchId,
                    DeduplicationKeyPrefix: $"blood-return-batch-created:{createdBatchId}",
                    ResourceType: "BLOOD_RETURN_BATCH",
                    ResourceId: createdBatchId,
                    ActionPath: "/inventory/returns",
                    Priority: NotificationPriority.Normal,
                    RequiresAck: false));
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Không thể gửi thông báo lô hoàn trả {BatchCode}.", batchDto.BatchCode);
            }
        }

        return batchDto;
    }

    public async Task<ReturnBatchDto> GetReturnBatchByCodeAsync(string batchCode, Guid userId)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(
            _context,
            userId,
            "Thông tin người dùng không hợp lệ.");

        var rawCode = batchCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã barcode lô hoàn trả (batchCode) không được để trống.");
        }

        var normalizedCode = rawCode.ToLowerInvariant();
        var batch = await BloodReturnProcessing.BuildReturnBatchDetailQuery(_context)
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.BatchCode.ToLower() == normalizedCode);

        if (batch == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy lô hoàn trả có mã '{rawCode}'.");
        }

        var canViewAll = await BloodRequestProcessing.HasHospitalWideClinicalAccessAsync(
            _context,
            userId,
            "BLOOD_RETURN_ALL_VIEW",
            "BLOOD_RETURN_APPROVE");

        if (!canViewAll && batch.DepartmentId != currentUser.DepartmentId)
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Bạn chỉ có quyền xem lô hoàn trả thuộc khoa của mình.");
        }

        return await MapReturnBatchToDtoAsync(batch, DateTime.UtcNow);
    }

    public async Task<PagedResult<ReturnBatchDto>> GetReturnBatchesAsync(ReturnBatchFilterDto filter, Guid userId)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(
            _context,
            userId,
            "Thông tin người dùng không hợp lệ.");

        BloodRequestProcessing.ValidatePagination(filter.PageNumber, filter.PageSize);

        var canViewAll = await BloodRequestProcessing.HasHospitalWideClinicalAccessAsync(
            _context,
            userId,
            "BLOOD_RETURN_ALL_VIEW",
            "BLOOD_RETURN_APPROVE");

        var query = BloodReturnProcessing.BuildReturnBatchDetailQuery(_context)
            .AsNoTracking();

        if (!canViewAll)
        {
            query = query.Where(b => b.DepartmentId == currentUser.DepartmentId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            if (!Enum.TryParse<ReturnBatchStatus>(filter.Status.Trim(), true, out var statusFilter))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Trạng thái lô hoàn trả '{filter.Status}' không hợp lệ.");
            }

            query = query.Where(b => b.Status == statusFilter);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(b =>
                EF.Functions.ILike(b.BatchCode, $"%{kw}%") ||
                (b.Department != null && EF.Functions.ILike(b.Department.DepartmentName, $"%{kw}%")) ||
                b.Returns.Any(r =>
                    EF.Functions.ILike(r.ReturnCode, $"%{kw}%") ||
                    (r.Allocation != null && r.Allocation.Bag != null && EF.Functions.ILike(r.Allocation.Bag.Barcode, $"%{kw}%"))));
        }

        var totalCount = await query.CountAsync();
        var batches = await query
            .OrderByDescending(b => b.CreatedAt)
            .ThenByDescending(b => b.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var bagIds = batches
            .SelectMany(b => b.Returns)
            .Where(r => r.Allocation != null)
            .Select(r => r.Allocation!.BagId)
            .Distinct()
            .ToList();

        var returnIds = batches
            .SelectMany(b => b.Returns)
            .Select(r => r.ReturnId)
            .Distinct()
            .ToList();

        var restockCounts = await BloodReturnProcessing.CountPreviousRestocksByBagIdsAsync(_context, bagIds);
        var clinicalWarningsMap = await BloodReturnProcessing.GetClinicalChecklistWarningsAsync(_context, returnIds);
        var now = DateTime.UtcNow;

        return new PagedResult<ReturnBatchDto>
        {
            Items = batches.Select(b => b.ToReturnBatchDto(restockCounts, clinicalWarningsMap, now)).ToList(),
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<ReturnBatchDto> ReceiveReturnBatchAsync(
        string batchCode,
        ReceiveReturnBatchRequest? request,
        Guid userId,
        string? ipAddress)
    {
        await BloodRequestProcessing.EnsureActiveUserAsync(
            _context,
            userId,
            "Thông tin người nhận lô hoàn trả không hợp lệ.");

        var rawCode = batchCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã barcode lô hoàn trả (batchCode) không được để trống.");
        }

        var receiveNotes = string.IsNullOrWhiteSpace(request?.Notes) ? null : request!.Notes!.Trim();
        if (receiveNotes != null && receiveNotes.Length > 500)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Ghi chú tiếp nhận tối đa 500 ký tự.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var normalizedCode = rawCode.ToLowerInvariant();
        var batch = await BloodReturnProcessing.BuildReturnBatchDetailQuery(_context)
            .FirstOrDefaultAsync(b => b.BatchCode.ToLower() == normalizedCode);

        if (batch == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy lô hoàn trả có mã '{rawCode}'.");
        }

        if (batch.Status == ReturnBatchStatus.RECEIVED_AT_BBNK || batch.Status == ReturnBatchStatus.COMPLETED)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Lô hoàn trả {batch.BatchCode} đã được Ngân hàng máu xác nhận tiếp nhận trước đó.");
        }

        if (batch.Status == ReturnBatchStatus.CANCELLED)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Lô hoàn trả {batch.BatchCode} đã bị hủy trước đó.");
        }

        if (batch.Status != ReturnBatchStatus.DISPATCHED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Lô hoàn trả {batch.BatchCode} đang ở trạng thái '{batch.Status}', chỉ có thể nhận lô đang ở trạng thái DISPATCHED.");
        }

        var now = DateTime.UtcNow;
        var oldStatus = batch.Status;

        batch.Status = ReturnBatchStatus.RECEIVED_AT_BBNK;
        batch.ReceivedByUserId = userId;
        batch.ReceivedAt = now;

        if (receiveNotes != null)
        {
            var mergedNotes = string.IsNullOrWhiteSpace(batch.Notes)
                ? $"[BBNK nhận lô] {receiveNotes}"
                : $"{batch.Notes}\n[BBNK nhận lô] {receiveNotes}";
            batch.Notes = mergedNotes.Length <= 500 ? mergedNotes : mergedNotes[..500];
        }

        foreach (var item in batch.Returns.Where(r => r.FinalAction == ReturnFinalAction.PENDING_INSPECTION))
        {
            item.ReceivedBy = userId;
        }

        var auditLog = BloodHandoverProcessing.BuildAuditLog(
            "blood_return_batches",
            batch.Id,
            ActionType.STATUS_CHANGE,
            new { status = oldStatus.ToString() },
            new
            {
                status = batch.Status.ToString(),
                receivedByUserId = batch.ReceivedByUserId,
                receivedAt = batch.ReceivedAt,
                notes = batch.Notes,
                itemCount = batch.Returns.Count
            },
            userId,
            ipAddress,
            BloodReturnProcessing.Truncate255($"Ngân hàng máu xác nhận nhận thùng lô hoàn trả {batch.BatchCode} gồm {batch.Returns.Count} túi máu."),
            now);

        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return await LoadReturnBatchDtoAsync(batch.Id, now);
    }

    public async Task<CancelBloodReturnResponse> CancelBloodReturnAsync(Guid returnId, CancelBloodReturnRequest? request, Guid userId, string? ipAddress)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin người hủy phiếu hoàn trả không hợp lệ.");

        if (returnId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu hoàn trả (returnId) không hợp lệ.");
        }

        var cancelReason = request?.CancelReason?.Trim();
        if (!string.IsNullOrWhiteSpace(cancelReason) && cancelReason.Length > 255)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lý do hủy phiếu hoàn trả tối đa 255 ký tự.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var bloodReturn = await _context.BloodReturns
            .Include(br => br.BloodReturnBatch)
            .Include(br => br.Allocation)
                .ThenInclude(a => a!.Bag)
            .Include(br => br.Allocation)
                .ThenInclude(a => a!.Request)
                    .ThenInclude(r => r!.Doctor)
            .FirstOrDefaultAsync(br => br.ReturnId == returnId);

        if (bloodReturn?.Allocation?.Request != null)
        {
            BloodRequestProcessing.EnsureSameDepartmentAccess(
                currentUser,
                bloodReturn.Allocation.Request,
                "Bạn chỉ có quyền hủy phiếu hoàn trả thuộc khoa của mình.");
        }

        if (bloodReturn?.BloodReturnBatch != null &&
            (bloodReturn.BloodReturnBatch.Status == ReturnBatchStatus.DISPATCHED ||
             bloodReturn.BloodReturnBatch.Status == ReturnBatchStatus.RECEIVED_AT_BBNK ||
             bloodReturn.BloodReturnBatch.Status == ReturnBatchStatus.COMPLETED))
        {
            throw new HttpException(StatusCodes.Status409Conflict,
                $"Lô hoàn trả {bloodReturn.BloodReturnBatch.BatchCode} đang ở trạng thái '{bloodReturn.BloodReturnBatch.Status}', không thể hủy phiếu hoàn trả.");
        }

        BloodReturnProcessing.ValidatePendingReturnForInspection(
            bloodReturn,
            returnId,
            bloodReturn?.Allocation?.Bag != null
                ? $"Túi máu {bloodReturn.Allocation.Bag.Barcode} đang ở trạng thái '{bloodReturn.Allocation.Bag.Status}', không hợp lệ để khôi phục về ISSUED."
                : "Túi máu không ở trạng thái LOCKED.");

        var bag = bloodReturn!.Allocation!.Bag!;
        var hasActiveDisposal = await _context.BloodDisposalItems
            .AsNoTracking()
            .Include(i => i.DisposalRecord)
            .AnyAsync(i =>
                i.BagId == bag.BagId &&
                i.DisposalRecord != null &&
                (i.DisposalRecord.Status == DisposalStatus.PENDING_APPROVAL || i.DisposalRecord.Status == DisposalStatus.APPROVED));

        if (hasActiveDisposal)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Túi máu {bag.Barcode} đang nằm trong biên bản tiêu hủy chờ xử lý, không thể hủy phiếu hoàn trả.");
        }

        var now = DateTime.UtcNow;
        var appliedCancelReason = string.IsNullOrWhiteSpace(cancelReason) ? null : cancelReason;
        var isExpired = bag.ExpiredAt <= now;

        bloodReturn.FinalAction = ReturnFinalAction.CANCELLED;
        bloodReturn.Qualified = false;
        bloodReturn.ProcessedAt = now;

        if (!isExpired)
        {
            bag.Status = BagStatus.ISSUED;
        }
        else
        {
            bag.Status = BagStatus.LOCKED;
            if (string.IsNullOrWhiteSpace(bag.DiscardReason))
            {
                bag.DiscardReason = "EXPIRED";
            }
        }

        var outcomeText = isExpired
            ? $"giữ nguyên LOCKED do túi {bag.Barcode} đã hết hạn sử dụng"
            : $"khôi phục túi {bag.Barcode} về ISSUED";

        var changeReason = string.IsNullOrWhiteSpace(appliedCancelReason)
            ? $"Lâm sàng hủy phiếu hoàn trả {bloodReturn.ReturnCode} lập nhầm; {outcomeText}."
            : $"Lâm sàng hủy phiếu hoàn trả {bloodReturn.ReturnCode} ({appliedCancelReason}); {outcomeText}.";

        var auditLog = BloodHandoverProcessing.BuildAuditLog(
            "blood_returns",
            bloodReturn.ReturnId,
            ActionType.STATUS_CHANGE,
            new { returnCode = bloodReturn.ReturnCode, finalAction = ReturnFinalAction.PENDING_INSPECTION.ToString(), bagStatus = BagStatus.LOCKED.ToString() },
            new
            {
                returnCode = bloodReturn.ReturnCode,
                finalAction = bloodReturn.FinalAction.ToString(),
                bagStatus = bag.Status.ToString(),
                keptLockedDueToExpiry = isExpired,
                cancelledBy = userId,
                cancelledAt = now,
                cancelReason = appliedCancelReason
            },
            userId,
            ipAddress,
            BloodReturnProcessing.Truncate255(changeReason),
            now);

        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        if (!isExpired)
        {
            var noteText = string.IsNullOrWhiteSpace(appliedCancelReason)
                ? $"Khôi phục trạng thái túi máu do hủy phiếu hoàn trả {bloodReturn.ReturnCode}"
                : $"Khôi phục trạng thái túi máu do hủy phiếu hoàn trả {bloodReturn.ReturnCode}: {appliedCancelReason}";

            _context.BloodBagStatusLogs.Add(new BloodBagStatusLog
            {
                BagId = bag.BagId,
                FromStatus = BagStatus.LOCKED,
                ToStatus = BagStatus.ISSUED,
                PerformedById = userId,
                AuditLogId = auditLog.LogId,
                Notes = BloodReturnProcessing.Truncate255(noteText),
                CreatedAt = now
            });
        }

        if (bloodReturn.BloodReturnBatch != null && bloodReturn.BloodReturnBatch.Status != ReturnBatchStatus.CANCELLED)
        {
            var hasRemainingActiveItems = await _context.BloodReturns
                .AnyAsync(r =>
                    r.BloodReturnBatchId == bloodReturn.BloodReturnBatch.Id &&
                    r.ReturnId != bloodReturn.ReturnId &&
                    r.FinalAction != ReturnFinalAction.CANCELLED);

            if (!hasRemainingActiveItems)
            {
                var oldBatchStatus = bloodReturn.BloodReturnBatch.Status;
                bloodReturn.BloodReturnBatch.Status = ReturnBatchStatus.CANCELLED;

                _context.AuditLogs.Add(BloodHandoverProcessing.BuildAuditLog(
                    "blood_return_batches",
                    bloodReturn.BloodReturnBatch.Id,
                    ActionType.STATUS_CHANGE,
                    new { status = oldBatchStatus.ToString() },
                    new { status = ReturnBatchStatus.CANCELLED.ToString(), cancelReason = appliedCancelReason },
                    userId,
                    ipAddress,
                    BloodReturnProcessing.Truncate255($"Tự động hủy lô hoàn trả {bloodReturn.BloodReturnBatch.BatchCode} do toàn bộ túi trong lô đã hủy hoàn trả."),
                    now));
            }
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return bloodReturn.ToCancelResponse(bag, currentUser, appliedCancelReason);
    }

    public async Task<PagedResult<PendingBloodReturnDto>> GetPendingBloodReturnsAsync(PendingBloodReturnFilterDto filter, Guid userId)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin người dùng không hợp lệ.");
        BloodRequestProcessing.ValidatePagination(filter.PageNumber, filter.PageSize);

        var canViewAll = await BloodRequestProcessing.HasHospitalWideClinicalAccessAsync(
            _context,
            userId,
            "BLOOD_RETURN_ALL_VIEW",
            "BLOOD_RETURN_APPROVE");

        var query = _context.BloodReturns
            .AsNoTracking()
            .Include(br => br.BloodReturnBatch)
            .Include(br => br.ReturnedByUser)
            .Include(br => br.Allocation)
                .ThenInclude(a => a!.Bag)
                    .ThenInclude(b => b!.ComponentType)
            .Include(br => br.Allocation)
                .ThenInclude(a => a!.Request)
                    .ThenInclude(r => r!.Doctor)
                        .ThenInclude(d => d!.Department)
            .Where(br =>
                br.FinalAction == ReturnFinalAction.PENDING_INSPECTION &&
                br.Allocation != null &&
                br.Allocation.Bag != null &&
                br.Allocation.Request != null);

        if (!canViewAll)
        {
            var departmentId = currentUser.DepartmentId;
            query = query.Where(br =>
                br.Allocation!.Request!.Doctor != null &&
                br.Allocation.Request.Doctor.DepartmentId == departmentId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(br =>
                EF.Functions.ILike(br.ReturnCode, $"%{kw}%") ||
                (br.BloodReturnBatch != null && EF.Functions.ILike(br.BloodReturnBatch.BatchCode, $"%{kw}%")) ||
                EF.Functions.ILike(br.Allocation!.Bag!.Barcode, $"%{kw}%") ||
                EF.Functions.ILike(br.Allocation.Request!.RequestCode, $"%{kw}%") ||
                EF.Functions.ILike(br.Allocation.Request.PatientCode, $"%{kw}%") ||
                EF.Functions.ILike(br.Allocation.Request.PatientName, $"%{kw}%") ||
                EF.Functions.ILike(br.ReturnReason, $"%{kw}%"));
        }

        var totalCount = await query.CountAsync();
        var now = DateTime.UtcNow;

        var returns = await query
            .OrderBy(br => br.ProcessedAt)
            .ThenBy(br => br.ReturnId)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var bagIds = returns.Select(r => r.Allocation!.BagId).Distinct().ToList();
        var returnIds = returns.Select(r => r.ReturnId).ToList();
        var restockCounts = await BloodReturnProcessing.CountPreviousRestocksByBagIdsAsync(_context, bagIds);
        var clinicalWarningsMap = await BloodReturnProcessing.GetClinicalChecklistWarningsAsync(_context, returnIds);

        return new PagedResult<PendingBloodReturnDto>
        {
            Items = returns.Select(br => br.ToPendingDto(
                restockCounts.GetValueOrDefault(br.Allocation!.BagId, 0),
                clinicalWarningsMap.GetValueOrDefault(br.ReturnId) ?? new List<string>(),
                now)).ToList(),
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<ReturnInspectionDto> ScanBloodReturnByBarcodeAsync(string barcode, Guid userId)
    {
        await BloodRequestProcessing.EnsureActiveUserAsync(_context, userId, "Thông tin người kiểm định không hợp lệ.");

        var rawBarcode = barcode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(rawBarcode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã vạch túi máu (barcode) không được để trống.");
        }

        var normalizedBarcode = rawBarcode.ToLower();
        var bag = await _context.BloodBags
            .AsNoTracking()
            .Include(b => b.ComponentType)
            .FirstOrDefaultAsync(b => b.Barcode.ToLower() == normalizedBarcode);

        if (bag == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy túi máu có mã vạch '{rawBarcode}'.");
        }

        var bloodReturn = await _context.BloodReturns
            .AsNoTracking()
            .Include(br => br.BloodReturnBatch)
            .Include(br => br.ReturnedByUser)
            .Include(br => br.Allocation)
                .ThenInclude(a => a!.Bag)
                    .ThenInclude(b => b!.ComponentType)
            .Include(br => br.Allocation)
                .ThenInclude(a => a!.Request)
                    .ThenInclude(r => r!.Doctor)
                        .ThenInclude(d => d!.Department)
            .Where(br =>
                br.Allocation != null &&
                br.Allocation.BagId == bag.BagId &&
                br.FinalAction != ReturnFinalAction.CANCELLED)
            .OrderByDescending(br => br.ProcessedAt)
            .ThenByDescending(br => br.ReturnId)
            .FirstOrDefaultAsync();

        if (bloodReturn?.Allocation?.Request == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Túi máu {bag.Barcode} chưa có phiếu hoàn trả nào trong hệ thống.");
        }

        if (bloodReturn.FinalAction != ReturnFinalAction.PENDING_INSPECTION)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Túi máu {bag.Barcode} (phiếu hoàn trả {bloodReturn.ReturnCode}) đã được xử lý trước đó với kết quả '{bloodReturn.FinalAction}'.");
        }

        if (bag.Status != BagStatus.LOCKED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu {bag.Barcode} đang ở trạng thái '{bag.Status}', không ở trạng thái phong tỏa (LOCKED) để kiểm định hoàn trả.");
        }

        var (previousLocationId, previousLocationName) = await BloodReturnProcessing.ResolvePreviousLocationAsync(
            _context,
            bloodReturn.Allocation.AllocationId,
            bag.BagId);

        var previousRestockCount = await BloodReturnProcessing.CountPreviousRestocksAsync(_context, bag.BagId);
        var clinicalWarningsMap = await BloodReturnProcessing.GetClinicalChecklistWarningsAsync(_context, new[] { bloodReturn.ReturnId });
        var clinicalWarnings = clinicalWarningsMap.GetValueOrDefault(bloodReturn.ReturnId) ?? new List<string>();

        return bloodReturn.ToInspectionDto(previousLocationId, previousLocationName, previousRestockCount, clinicalWarnings, DateTime.UtcNow);
    }

    public async Task<ProcessBloodReturnResponse> ProcessBloodReturnAsync(Guid returnId, ProcessBloodReturnRequest request, Guid userId, string? ipAddress)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin người kiểm định không hợp lệ.");

        if (returnId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu hoàn trả (returnId) không hợp lệ.");
        }

        if (request.Action != ReturnFinalAction.RESTOCK && request.Action != ReturnFinalAction.DISCARD)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Quyết định xử lý hoàn trả (action) chỉ được phép là 'RESTOCK' hoặc 'DISCARD'.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var bloodReturn = await _context.BloodReturns
            .Include(br => br.BloodReturnBatch)
            .Include(br => br.Allocation)
                .ThenInclude(a => a!.Bag)
                    .ThenInclude(b => b!.ComponentType)
            .Include(br => br.Allocation)
                .ThenInclude(a => a!.Request)
            .FirstOrDefaultAsync(br => br.ReturnId == returnId);

        BloodReturnProcessing.ValidatePendingReturnForInspection(
            bloodReturn,
            returnId,
            bloodReturn?.Allocation?.Bag != null
                ? $"Túi máu {bloodReturn.Allocation.Bag.Barcode} đang ở trạng thái '{bloodReturn.Allocation.Bag.Status}', chỉ có thể kiểm định túi đang phong tỏa (LOCKED)."
                : "Túi máu không ở trạng thái LOCKED.");

        if (bloodReturn!.BloodReturnBatch != null)
        {
            var batchStatus = bloodReturn.BloodReturnBatch.Status;
            if (batchStatus is ReturnBatchStatus.PREPARING or ReturnBatchStatus.DISPATCHED)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Lô hoàn trả {bloodReturn.BloodReturnBatch.BatchCode} đang ở trạng thái '{batchStatus}'. Ngân hàng máu phải quét mã lô xác nhận nhận thùng (RECEIVED_AT_BBNK) trước khi kiểm định từng túi.");
            }

            if (batchStatus is ReturnBatchStatus.CANCELLED or ReturnBatchStatus.COMPLETED)
            {
                throw new HttpException(StatusCodes.Status409Conflict,
                    $"Lô hoàn trả {bloodReturn.BloodReturnBatch.BatchCode} đang ở trạng thái '{batchStatus}', không thể kiểm định thêm túi.");
            }
        }

        var bag = bloodReturn.Allocation!.Bag!;
        var now = DateTime.UtcNow;
        var receivedAtBbnk = BloodReturnProcessing.ResolveBbnkReceivedAt(bloodReturn, now);
        var oldFinalAction = bloodReturn.FinalAction;
        var oldQualified = bloodReturn.Qualified;
        var oldBagStatus = bag.Status;
        var oldLocationId = bag.LocationId;
        var oldAllocationStatus = bloodReturn.Allocation.Status;

        StorageLocation targetLocation;
        string? appliedDiscardReason = null;
        string responseMessage;

        if (request.Action == ReturnFinalAction.RESTOCK)
        {
            var previousRestockCount = await BloodReturnProcessing.CountPreviousRestocksAsync(_context, bag.BagId);
            targetLocation = await BloodReturnProcessing.ValidateRestockTargetLocationAsync(
                _context,
                bag,
                previousRestockCount,
                request.Checklist,
                request.NewStorageLocationId,
                now,
                bloodReturn.Allocation.IssuedAt,
                receivedAtBbnk);

            bloodReturn.ReceivedBy = userId;
            bloodReturn.ProcessedAt = now;
            bloodReturn.Allocation.Status = AllocationStatus.RETURNED;
            bloodReturn.Qualified = true;
            bloodReturn.FinalAction = ReturnFinalAction.RESTOCK;
            bag.Status = BagStatus.AVAILABLE;
            bag.LocationId = targetLocation.LocationId;

            responseMessage = $"Kiểm định đạt chuẩn: Đã tái nhập kho túi máu {bag.Barcode} vào '{targetLocation.RefrigeratorName} - {targetLocation.ShelfNumber}'.";
        }
        else
        {
            bloodReturn.ReceivedBy = userId;
            bloodReturn.ProcessedAt = now;
            bloodReturn.Allocation.Status = AllocationStatus.RETURNED;
            appliedDiscardReason = BloodReturnProcessing.ResolveDiscardReason(request, bloodReturn.ReturnReason);
            targetLocation = await BloodReturnProcessing.ResolveDiscardHoldLocationAsync(_context, request.NewStorageLocationId);

            bloodReturn.Qualified = false;
            bloodReturn.FinalAction = ReturnFinalAction.DISCARD;
            bag.Status = BagStatus.LOCKED;
            bag.LocationId = targetLocation.LocationId;
            bag.DiscardReason = appliedDiscardReason;

            responseMessage = $"Từ chối tái nhập kho: Túi máu {bag.Barcode} được giữ trạng thái tạm khóa (LOCKED), đưa vào khu vực chờ hủy '{targetLocation.RefrigeratorName} - {targetLocation.ShelfNumber}' để lập biên bản tiêu hủy.";
        }

        var auditLog = BloodHandoverProcessing.BuildAuditLog(
            "blood_returns",
            bloodReturn.ReturnId,
            ActionType.STATUS_CHANGE,
            new
            {
                finalAction = oldFinalAction.ToString(),
                qualified = oldQualified,
                bagStatus = oldBagStatus.ToString(),
                locationId = oldLocationId,
                allocationStatus = oldAllocationStatus.ToString()
            },
            new
            {
                finalAction = bloodReturn.FinalAction.ToString(),
                qualified = bloodReturn.Qualified,
                bagStatus = bag.Status.ToString(),
                volumeMl = bag.VolumeMl,
                locationId = bag.LocationId,
                allocationStatus = bloodReturn.Allocation.Status.ToString(),
                discardReason = appliedDiscardReason,
                checklist = request.Checklist
            },
            userId,
            ipAddress,
            BloodReturnProcessing.Truncate255($"{responseMessage} (Thể tích túi: {bag.VolumeMl} ml)"),
            now);

        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        _context.BloodBagStatusLogs.Add(new BloodBagStatusLog
        {
            BagId = bag.BagId,
            FromStatus = BagStatus.LOCKED,
            ToStatus = bag.Status,
            PerformedById = userId,
            AuditLogId = auditLog.LogId,
            Notes = BloodReturnProcessing.Truncate255(responseMessage),
            CreatedAt = now
        });

        await _context.SaveChangesAsync();

        if (bloodReturn.BloodReturnBatch != null)
        {
            var hasRemainingPending = await _context.BloodReturns
                .AnyAsync(r =>
                    r.BloodReturnBatchId == bloodReturn.BloodReturnBatch.Id &&
                    r.FinalAction == ReturnFinalAction.PENDING_INSPECTION);

            if (!hasRemainingPending)
            {
                var oldBatchStatus = bloodReturn.BloodReturnBatch.Status;
                bloodReturn.BloodReturnBatch.Status = ReturnBatchStatus.COMPLETED;
                bloodReturn.BloodReturnBatch.CompletedAt = now;

                _context.AuditLogs.Add(BloodHandoverProcessing.BuildAuditLog(
                    "blood_return_batches",
                    bloodReturn.BloodReturnBatch.Id,
                    ActionType.STATUS_CHANGE,
                    new { status = oldBatchStatus.ToString() },
                    new
                    {
                        status = ReturnBatchStatus.COMPLETED.ToString(),
                        completedAt = now
                    },
                    userId,
                    ipAddress,
                    BloodReturnProcessing.Truncate255($"Hoàn tất kiểm định toàn bộ túi máu trong lô hoàn trả {bloodReturn.BloodReturnBatch.BatchCode}."),
                    now));

                await _context.SaveChangesAsync();
            }
        }

        await transaction.CommitAsync();

        return bloodReturn.ToProcessResponse(bag, targetLocation, appliedDiscardReason, currentUser, responseMessage);
    }

    private async Task<ReturnBatchDto> LoadReturnBatchDtoAsync(Guid batchId, DateTime nowUtc)
    {
        var batch = await BloodReturnProcessing.BuildReturnBatchDetailQuery(_context)
            .AsNoTracking()
            .FirstAsync(b => b.Id == batchId);

        return await MapReturnBatchToDtoAsync(batch, nowUtc);
    }

    private async Task<ReturnBatchDto> MapReturnBatchToDtoAsync(BloodReturnBatch batch, DateTime nowUtc)
    {
        var bagIds = batch.Returns
            .Where(r => r.Allocation != null)
            .Select(r => r.Allocation!.BagId)
            .Distinct()
            .ToList();

        var returnIds = batch.Returns
            .Select(r => r.ReturnId)
            .Distinct()
            .ToList();

        var restockCounts = await BloodReturnProcessing.CountPreviousRestocksByBagIdsAsync(_context, bagIds);
        var clinicalWarningsMap = await BloodReturnProcessing.GetClinicalChecklistWarningsAsync(_context, returnIds);

        return batch.ToReturnBatchDto(restockCounts, clinicalWarningsMap, nowUtc);
    }

    public async Task<EligibleReturnBagsResponse> GetEligibleReturnBagsAsync(Guid userId)
    {
        var currentUser = await BloodRequestProcessing.LoadActiveUserAsync(_context, userId, "Thông tin người dùng không hợp lệ.");
        var canViewAll = await BloodRequestProcessing.HasHospitalWideClinicalAccessAsync(
            _context,
            userId,
            "BLOOD_RETURN_ALL_VIEW",
            "BLOOD_RETURN_APPROVE");

        var query = _context.BloodAllocations
            .AsNoTracking()
            .Include(a => a.Bag)
                .ThenInclude(b => b!.ComponentType)
            .Include(a => a.Request)
                .ThenInclude(r => r!.Doctor)
            .Include(a => a.ReceivedByUser)
            .Include(a => a.BloodReturns)
            .Where(a =>
                a.Status != AllocationStatus.CANCELLED &&
                a.Bag != null &&
                a.Request != null &&
                a.Request.Status != RequestStatus.DRAFT &&
                a.Request.Status != RequestStatus.REJECTED);

        if (!canViewAll)
        {
            var departmentId = currentUser.DepartmentId;
            query = query.Where(a => a.Request!.Doctor != null && a.Request.Doctor.DepartmentId == departmentId);
        }

        var allocations = await query
            .OrderByDescending(a => a.IssuedAt ?? a.ReservedAt)
            .ThenByDescending(a => a.AllocationId)
            .ToListAsync();

        var now = DateTime.UtcNow;
        var eligibleBags = new List<EligibleReturnBagDto>();
        var ineligibleBags = new List<IneligibleReturnBagDto>();

        foreach (var alloc in allocations)
        {
            var bag = alloc.Bag!;
            var req = alloc.Request!;
            var hasPendingReturn = alloc.BloodReturns.Any(r => r.FinalAction == ReturnFinalAction.PENDING_INSPECTION);
            var isEligible =
                !hasPendingReturn &&
                bag.Status == BagStatus.ISSUED &&
                (alloc.Status == AllocationStatus.ISSUED || alloc.Status == AllocationStatus.COMPLETED);

            var bloodGroup = BloodCompatibilityRules.FormatBloodGroup(bag.BloodType, bag.RhFactor);

            if (isEligible)
            {
                eligibleBags.Add(new EligibleReturnBagDto
                {
                    AllocationId = alloc.AllocationId,
                    BagId = bag.BagId,
                    Barcode = bag.Barcode,
                    ComponentCode = bag.ComponentType?.TypeCode ?? ComponentCode.WB,
                    ComponentName = bag.ComponentType?.TypeName ?? string.Empty,
                    BloodType = bloodGroup,
                    VolumeMl = bag.VolumeMl,
                    ExpiredAt = bag.ExpiredAt,
                    IsExpired = bag.ExpiredAt <= now,
                    RequestId = req.RequestId,
                    RequestCode = req.RequestCode,
                    PatientCode = req.PatientCode,
                    PatientName = req.PatientName,
                    AllocationStatus = alloc.Status,
                    BagStatus = bag.Status,
                    IssuedAt = alloc.IssuedAt,
                    ReceivedByName = alloc.ReceivedByUser?.FullName,
                    IsReceivedAtClinical = alloc.Status == AllocationStatus.COMPLETED
                });
            }
            else
            {
                ineligibleBags.Add(new IneligibleReturnBagDto
                {
                    AllocationId = alloc.AllocationId,
                    BagId = bag.BagId,
                    Barcode = bag.Barcode,
                    ComponentName = bag.ComponentType?.TypeName ?? string.Empty,
                    BloodType = bloodGroup,
                    VolumeMl = bag.VolumeMl,
                    RequestCode = req.RequestCode,
                    PatientCode = req.PatientCode,
                    PatientName = req.PatientName,
                    AllocationStatus = alloc.Status,
                    BagStatus = bag.Status,
                    IneligibleReason = ResolveIneligibleReason(bag.Status, alloc.Status, hasPendingReturn)
                });
            }
        }

        return new EligibleReturnBagsResponse
        {
            EligibleBags = eligibleBags,
            IneligibleBags = ineligibleBags
        };
    }

    private static string ResolveIneligibleReason(BagStatus bagStatus, AllocationStatus allocStatus, bool hasPendingReturn)
    {
        if (hasPendingReturn) return "Đang có phiếu hoàn trả chờ kiểm định";
        if (bagStatus == BagStatus.TRANSFUSED) return "Đã truyền cho người bệnh (không thể hoàn trả)";
        if (bagStatus == BagStatus.RESERVED || allocStatus == AllocationStatus.RESERVED) return "Đang giữ chỗ tại kho (chưa xuất kho)";
        if (allocStatus == AllocationStatus.RETURNED) return "Đã xử lý hoàn trả trước đó";
        if (bagStatus == BagStatus.LOCKED) return "Túi máu đang bị khóa / biệt trữ";
        if (bagStatus == BagStatus.DISCARDED) return "Túi máu đã bị tiêu hủy";
        return $"Trạng thái không hợp lệ ({bagStatus})";
    }
}
