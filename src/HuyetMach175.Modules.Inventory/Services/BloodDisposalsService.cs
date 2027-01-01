using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Inventory.DTOs.BloodDisposals;
using HuyetMach175.Modules.Inventory.DTOs.Common;
using HuyetMach175.Modules.Inventory.Mappings;
using HuyetMach175.Modules.Inventory.Processing;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using HuyetMach175.SharedKernel.Notifications;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HuyetMach175.Modules.Inventory.Services;

public class BloodDisposalsService : IBloodDisposalsService
{
    private readonly ApplicationDbContext _context;
    private readonly INotificationIngestionService? _notificationService;
    private readonly ILogger<BloodDisposalsService>? _logger;

    public BloodDisposalsService(
        ApplicationDbContext context,
        INotificationIngestionService? notificationService = null,
        ILogger<BloodDisposalsService>? logger = null)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<PagedResult<DisposalRecordDto>> GetDisposalsAsync(DisposalFilterDto filter)
    {
        if (filter.PageNumber < 1)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Số trang (pageNumber) phải lớn hơn hoặc bằng 1.");
        }

        if (filter.PageSize < 1 || filter.PageSize > 100)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Kích thước trang (pageSize) phải nằm trong khoảng từ 1 đến 100.");
        }

        var query = _context.BloodDisposalRecords
            .AsNoTracking()
            .Include(r => r.Items)
                .ThenInclude(i => i.BloodBag)
            .Include(r => r.RequestedByUser)
            .Include(r => r.ApprovedByUser)
            .Include(r => r.DisposedByUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            if (!Enum.TryParse<DisposalStatus>(filter.Status.Trim(), true, out var parsedStatus))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Trạng thái biên bản hủy '{filter.Status}' không hợp lệ.");
            }
            query = query.Where(r => r.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(filter.Reason))
        {
            if (!Enum.TryParse<DisposalReason>(filter.Reason.Trim(), true, out var parsedReason))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Lý do tiêu hủy '{filter.Reason}' không hợp lệ.");
            }
            query = query.Where(r => r.Reason == parsedReason);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(r =>
                EF.Functions.ILike(r.DisposalCode, $"%{kw}%") ||
                r.Items.Any(i => i.BloodBag != null && EF.Functions.ILike(i.BloodBag.Barcode, $"%{kw}%")));
        }

        if (filter.FromDate.HasValue)
        {
            var fromUtc = DateTime.SpecifyKind(filter.FromDate.Value.Date, DateTimeKind.Utc);
            query = query.Where(r => r.RequestedAt >= fromUtc);
        }

        if (filter.ToDate.HasValue)
        {
            var toUtc = DateTime.SpecifyKind(filter.ToDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            query = query.Where(r => r.RequestedAt <= toUtc);
        }

        var totalCount = await query.CountAsync();

        var records = await query
            .OrderByDescending(r => r.RequestedAt)
            .ThenByDescending(r => r.DisposalId)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var items = records.Select(r => r.ToRecordDto()).ToList();

        return new PagedResult<DisposalRecordDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<DisposalDetailDto> GetDisposalByIdAsync(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu đề xuất tiêu hủy không hợp lệ.");
        }

        var r = await _context.BloodDisposalRecords
            .AsNoTracking()
            .Include(r => r.Items)
                .ThenInclude(i => i.BloodBag)
                    .ThenInclude(b => b!.ComponentType)
            .Include(r => r.Items)
                .ThenInclude(i => i.BloodBag)
                    .ThenInclude(b => b!.Location)
            .Include(r => r.RequestedByUser)
            .Include(r => r.ApprovedByUser)
            .Include(r => r.DisposedByUser)
            .FirstOrDefaultAsync(r => r.DisposalId == id);

        if (r == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu đề xuất tiêu hủy với mã #{id}.");
        }

        return r.ToDetailDto();
    }

    public async Task<CreateDisposalResponse> CreateDisposalAsync(CreateDisposalRequest request, Guid userId, string? ipAddress)
    {
        if (request.Barcodes == null || request.Barcodes.Count == 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vui lòng chọn ít nhất 1 mã vạch (barcode) túi máu cần tiêu hủy.");
        }

        var rawBarcodes = request.Barcodes
            .Where(b => !string.IsNullOrWhiteSpace(b))
            .Select(b => b.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (rawBarcodes.Count == 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Danh sách mã vạch (barcode) không hợp lệ.");
        }

        var bags = await _context.BloodBags
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .Where(b => rawBarcodes.Contains(b.Barcode))
            .ToListAsync();

        var foundBarcodes = bags.Select(b => b.Barcode).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = rawBarcodes.Where(b => !foundBarcodes.Contains(b)).ToList();
        if (missing.Count > 0)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy các túi máu với mã barcode: {string.Join(", ", missing)}.");
        }

        var discarded = bags.Where(b => b.Status == BagStatus.DISCARDED).Select(b => b.Barcode).ToList();
        if (discarded.Count > 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Các túi máu sau đã được tiêu hủy trước đó: {string.Join(", ", discarded)}.");
        }

        var reservedBags = bags.Where(b => b.Status == BagStatus.RESERVED).Select(b => b.Barcode).ToList();
        if (reservedBags.Count > 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Không thể đề xuất tiêu hủy túi máu đang giữ chỗ cho phiếu yêu cầu (RESERVED): {string.Join(", ", reservedBags)}. Vui lòng hủy giữ chỗ hoặc đổi túi thay thế trước.");
        }

        var invalidStatus = bags.Where(b => b.Status is BagStatus.TRANSFUSED or BagStatus.ISSUED or BagStatus.PROCESSED).Select(b => $"{b.Barcode} ({b.Status})").ToList();
        if (invalidStatus.Count > 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Không thể đề xuất tiêu hủy các túi máu đang ở trạng thái: {string.Join(", ", invalidStatus)}.");
        }

        var bagIds = bags.Select(b => b.BagId).ToList();

        var activeReservedBarcodes = await _context.BloodAllocations
            .AsNoTracking()
            .Include(a => a.Bag)
            .Where(a => bagIds.Contains(a.BagId) && a.Status == AllocationStatus.RESERVED)
            .Select(a => a.Bag!.Barcode)
            .Distinct()
            .ToListAsync();

        if (activeReservedBarcodes.Count > 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Không thể đề xuất tiêu hủy túi máu đang có lượt giữ chỗ hiệu lực (RESERVED): {string.Join(", ", activeReservedBarcodes)}.");
        }

        var pendingInspectionBarcodes = await _context.BloodReturns
            .AsNoTracking()
            .Include(br => br.Allocation)
                .ThenInclude(a => a!.Bag)
            .Where(br =>
                br.FinalAction == ReturnFinalAction.PENDING_INSPECTION &&
                br.Allocation != null &&
                bagIds.Contains(br.Allocation.BagId))
            .Select(br => br.Allocation!.Bag!.Barcode)
            .Distinct()
            .ToListAsync();

        if (pendingInspectionBarcodes.Count > 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Không thể đưa vào biên bản tiêu hủy vì túi máu đang chờ kiểm định hoàn trả (PENDING_INSPECTION): {string.Join(", ", pendingInspectionBarcodes)}.");
        }

        var pendingItems = await _context.BloodDisposalItems
            .Include(i => i.DisposalRecord)
            .Include(i => i.BloodBag)
            .Where(i => bagIds.Contains(i.BagId) && i.DisposalRecord != null &&
                        (i.DisposalRecord.Status == DisposalStatus.PENDING_APPROVAL || i.DisposalRecord.Status == DisposalStatus.APPROVED))
            .ToListAsync();

        if (pendingItems.Count > 0)
        {
            var conflictBarcodes = pendingItems.Select(i => i.BloodBag?.Barcode ?? i.BagId.ToString()).Distinct().ToList();
            throw new HttpException(StatusCodes.Status400BadRequest, $"Các túi máu sau hiện đã nằm trong biên bản tiêu hủy đang chờ xử lý: {string.Join(", ", conflictBarcodes)}.");
        }

        var now = DateTime.UtcNow;

        return await PostgresExceptionHelper.ExecuteWithUniqueRetryAsync(
            _context,
            async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                var trackedBags = await _context.BloodBags
                    .Where(b => bagIds.Contains(b.BagId))
                    .ToListAsync();

                var todayPrefix = $"DSP-{VietnamClock.ConvertUtcToVietnam(now):yyyyMMdd}-";
                var countToday = await _context.BloodDisposalRecords
                    .CountAsync(r => r.DisposalCode.StartsWith(todayPrefix));
                var seq = countToday + 1;
                var disposalCode = $"{todayPrefix}{seq:D4}";

                while (await _context.BloodDisposalRecords.AnyAsync(r => r.DisposalCode == disposalCode))
                {
                    seq++;
                    disposalCode = $"{todayPrefix}{seq:D4}";
                }

                var record = new BloodDisposalRecord
                {
                    DisposalCode = disposalCode,
                    Reason = request.Reason,
                    Notes = request.Notes?.Trim(),
                    Status = DisposalStatus.PENDING_APPROVAL,
                    TotalBags = trackedBags.Count,
                    RequestedBy = userId,
                    RequestedAt = now
                };

                _context.BloodDisposalRecords.Add(record);
                await _context.SaveChangesAsync();

                var bagTransitions = new List<(BloodBag Bag, BagStatus FromStatus, BagStatus ToStatus)>();

                foreach (var bag in trackedBags)
                {
                    var prevStatus = bag.Status;
                    bag.Status = BagStatus.LOCKED;

                    var item = new BloodDisposalItem
                    {
                        DisposalId = record.DisposalId,
                        BagId = bag.BagId,
                        PreviousStatus = prevStatus,
                        IsVerified = true,
                        VerifiedAt = now
                    };
                    _context.BloodDisposalItems.Add(item);
                    bagTransitions.Add((bag, prevStatus, BagStatus.LOCKED));
                }

                await _context.SaveChangesAsync();

                var totalVolumeMl = trackedBags.Sum(b => b.VolumeMl);
                var auditLog = new AuditLog
                {
                    TableName = "blood_disposal_records",
                    RecordId = record.DisposalId,
                    ActionType = ActionType.INSERT,
                    OldState = null,
                    NewState = JsonSerializer.Serialize(new
                    {
                        disposalId = record.DisposalId,
                        disposalCode = record.DisposalCode,
                        totalBags = trackedBags.Count,
                        totalVolumeMl,
                        barcodes = trackedBags.Select(b => b.Barcode).ToList(),
                        reason = record.Reason.ToString(),
                        status = record.Status.ToString()
                    }),
                    PerformedBy = userId,
                    IpAddress = ipAddress,
                    ChangeReason = $"Lập biên bản đề xuất tiêu hủy {disposalCode} cho lô {trackedBags.Count} túi máu ({totalVolumeMl} ml) (Lý do: {BloodDisposalMappings.FormatDisposalReasonText(record.Reason)}).",
                    CreatedAt = now
                };

                _context.AuditLogs.Add(auditLog);
                await _context.SaveChangesAsync();

                AddBagStatusLogs(bagTransitions, userId, auditLog.LogId, auditLog.ChangeReason!, now);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                if (_notificationService != null)
                {
                    try
                    {
                        await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                            Title: $"Đề xuất tiêu hủy {record.DisposalCode} ({trackedBags.Count} túi) chờ phê duyệt",
                            Content: $"Ngân hàng máu vừa lập biên bản đề xuất tiêu hủy {record.DisposalCode} gồm {trackedBags.Count} túi máu (Lý do: {BloodDisposalMappings.FormatDisposalReasonText(record.Reason)}). Kính mời lãnh đạo kiểm tra và phê duyệt.",
                            NotificationType: "BLOOD_DISPOSAL_PROPOSED",
                            SourceModule: "Inventory",
                            PermissionCode: "DISPOSAL_APPROVE",
                            ExcludeUserId: userId,
                            SourceEventId: record.DisposalId,
                            DeduplicationKeyPrefix: $"blood-disposal-proposed:{record.DisposalId}",
                            ResourceType: "BLOOD_DISPOSAL",
                            ResourceId: record.DisposalId,
                            ActionPath: "/inventory/disposal-approvals",
                            Priority: NotificationPriority.Normal,
                            RequiresAck: false));
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogWarning(ex, "Không thể gửi thông báo đề xuất tiêu hủy {DisposalCode}.", record.DisposalCode);
                    }
                }

                return new CreateDisposalResponse
                {
                    DisposalId = record.DisposalId,
                    DisposalCode = record.DisposalCode,
                    TotalBags = trackedBags.Count,
                    TotalVolumeMl = totalVolumeMl,
                    Reason = record.Reason.ToString(),
                    ReasonText = BloodDisposalMappings.FormatDisposalReasonText(record.Reason),
                    Status = record.Status.ToString(),
                    StatusText = BloodDisposalMappings.FormatDisposalStatusText(record.Status),
                    RequestedAt = record.RequestedAt,
                    Message = $"Lập biên bản đề xuất tiêu hủy thành công cho lô {trackedBags.Count} túi máu ({totalVolumeMl} ml)."
                };
            },
            "Không thể sinh mã biên bản tiêu hủy do có nhiều yêu cầu đồng thời. Vui lòng thử lại.");
    }

    public async Task<DisposalDetailDto> CancelDisposalAsync(Guid id, CancelDisposalRequest? request, Guid userId, string? ipAddress)
    {
        if (id == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phiếu đề xuất tiêu hủy không hợp lệ.");
        }

        var record = await _context.BloodDisposalRecords
            .Include(r => r.Items)
                .ThenInclude(i => i.BloodBag)
            .FirstOrDefaultAsync(r => r.DisposalId == id);

        if (record == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu đề xuất tiêu hủy với mã #{id}.");
        }

        if (record.Status != DisposalStatus.PENDING_APPROVAL)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Chỉ có thể rút biên bản khi đang ở trạng thái chờ phê duyệt (PENDING_APPROVAL). Trạng thái hiện tại: {record.Status}.");
        }

        var now = DateTime.UtcNow;
        using var transaction = await _context.Database.BeginTransactionAsync();

        var oldDisposalStatus = record.Status;

        record.Status = DisposalStatus.CANCELLED;

        if (!string.IsNullOrWhiteSpace(request?.Reason))
        {
            var cancelNote = $"[Rút đơn vào {now:dd/MM/yyyy HH:mm}]: {request.Reason.Trim()}";
            record.Notes = string.IsNullOrWhiteSpace(record.Notes)
                ? cancelNote
                : $"{record.Notes}\n{cancelNote}";
        }

        var (bagTransitions, revertedCount, keptLockedCount) =
            await RevertDisposalBagsWithNoResurrectionGuardAsync(record, now);

        var auditLog = new AuditLog
        {
            TableName = "blood_disposal_records",
            RecordId = record.DisposalId,
            ActionType = ActionType.STATUS_CHANGE,
            OldState = JsonSerializer.Serialize(new
            {
                status = oldDisposalStatus.ToString()
            }),
            NewState = JsonSerializer.Serialize(new
            {
                status = record.Status.ToString(),
                totalBagsReverted = revertedCount,
                totalBagsKeptLocked = keptLockedCount,
                reason = request?.Reason
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = $"Rút biên bản đề xuất tiêu hủy {record.DisposalCode}. Khôi phục trạng thái cho {revertedCount} túi máu" +
                           (keptLockedCount > 0 ? $" (giữ nguyên LOCKED {keptLockedCount} túi do hết hạn / TTI+ / hoàn trả không đạt)" : "") + "." +
                           (string.IsNullOrWhiteSpace(request?.Reason) ? "" : $" Lý do: {request.Reason.Trim()}"),
            CreatedAt = now
        };

        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        AddBagStatusLogs(bagTransitions, userId, auditLog.LogId, auditLog.ChangeReason!, now);
        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return await GetDisposalByIdAsync(record.DisposalId);
    }

    public async Task<DisposalDetailDto> ApproveDisposalAsync(Guid id, ApproveDisposalRequest request, Guid userId, string? ipAddress)
    {
        if (id == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã biên bản đề xuất tiêu hủy không hợp lệ.");
        }

        var record = await _context.BloodDisposalRecords
            .Include(r => r.Items)
                .ThenInclude(i => i.BloodBag)
            .FirstOrDefaultAsync(r => r.DisposalId == id);

        if (record == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy biên bản đề xuất tiêu hủy với mã #{id}.");
        }

        if (record.Status != DisposalStatus.PENDING_APPROVAL)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Biên bản đang ở trạng thái '{record.Status}'. Chỉ có thể xét duyệt biên bản đang chờ phê duyệt (PENDING_APPROVAL).");
        }

        if (record.RequestedBy == userId)
        {
            throw new HttpException(StatusCodes.Status403Forbidden,
                "Người lập biên bản tiêu hủy không được phép tự phê duyệt hoặc từ chối biên bản của chính mình.");
        }

        var now = DateTime.UtcNow;
        using var transaction = await _context.Database.BeginTransactionAsync();

        if (request.IsApproved)
        {
            record.Status = DisposalStatus.APPROVED;
            record.ApprovedBy = userId;
            record.ApprovedAt = now;
            record.RejectionReason = null;

            var approvedVolumeMl = record.Items.Sum(i => i.BloodBag?.VolumeMl ?? 0);
            var auditLog = new AuditLog
            {
                TableName = "blood_disposal_records",
                RecordId = record.DisposalId,
                ActionType = ActionType.STATUS_CHANGE,
                OldState = JsonSerializer.Serialize(new { status = DisposalStatus.PENDING_APPROVAL.ToString() }),
                NewState = JsonSerializer.Serialize(new
                {
                    status = record.Status.ToString(),
                    approvedBy = userId,
                    totalBags = record.Items.Count,
                    totalVolumeMl = approvedVolumeMl
                }),
                PerformedBy = userId,
                IpAddress = ipAddress,
                ChangeReason = $"Lãnh đạo phê duyệt biên bản tiêu hủy {record.DisposalCode} cho lô {record.Items.Count} túi máu ({approvedVolumeMl} ml). Chuyển sang chờ tiêu hủy vật lý.",
                CreatedAt = now
            };
            _context.AuditLogs.Add(auditLog);
            await _context.SaveChangesAsync();
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.RejectionReason))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Vui lòng nhập lý do từ chối phê duyệt biên bản tiêu hủy.");
            }

            record.Status = DisposalStatus.REJECTED;
            record.ApprovedBy = userId;
            record.ApprovedAt = now;
            record.RejectionReason = request.RejectionReason.Trim();

            var (bagTransitions, revertedCount, keptLockedCount) =
                await RevertDisposalBagsWithNoResurrectionGuardAsync(record, now);

            var auditLog = new AuditLog
            {
                TableName = "blood_disposal_records",
                RecordId = record.DisposalId,
                ActionType = ActionType.STATUS_CHANGE,
                OldState = JsonSerializer.Serialize(new { status = DisposalStatus.PENDING_APPROVAL.ToString() }),
                NewState = JsonSerializer.Serialize(new
                {
                    status = record.Status.ToString(),
                    rejectionReason = record.RejectionReason,
                    approvedBy = userId,
                    revertedBags = revertedCount,
                    keptLockedBags = keptLockedCount
                }),
                PerformedBy = userId,
                IpAddress = ipAddress,
                ChangeReason = $"Lãnh đạo từ chối biên bản tiêu hủy {record.DisposalCode}. Khôi phục trạng thái cho {revertedCount} túi máu" +
                               (keptLockedCount > 0 ? $" (giữ nguyên LOCKED {keptLockedCount} túi do hết hạn / TTI+ / hoàn trả không đạt)" : "") +
                               $". Lý do: {record.RejectionReason}",
                CreatedAt = now
            };
            _context.AuditLogs.Add(auditLog);
            await _context.SaveChangesAsync();

            AddBagStatusLogs(bagTransitions, userId, auditLog.LogId, auditLog.ChangeReason!, now);
            await _context.SaveChangesAsync();
        }

        await transaction.CommitAsync();

        return await GetDisposalByIdAsync(record.DisposalId);
    }

    private async Task<(List<(BloodBag Bag, BagStatus FromStatus, BagStatus ToStatus)> Transitions, int RevertedCount, int KeptLockedCount)>
        RevertDisposalBagsWithNoResurrectionGuardAsync(BloodDisposalRecord record, DateTime now)
    {
        var bags = record.Items
            .Where(i => i.BloodBag != null)
            .Select(i => i.BloodBag!)
            .ToList();

        var bagIds = bags.Select(b => b.BagId).Distinct().ToList();
        var labLookupIds = bagIds
            .Concat(bags.Where(b => b.ParentBagId.HasValue).Select(b => b.ParentBagId!.Value))
            .Distinct()
            .ToList();

        var failedLabBagIds = await _context.BloodTestResults
            .AsNoTracking()
            .Where(tr => labLookupIds.Contains(tr.BagId) &&
                         (tr.OverallConclusion == OverallConclusion.FAILED ||
                          tr.HivResult == TestResult.POSITIVE ||
                          tr.HbvResult == TestResult.POSITIVE ||
                          tr.HcvResult == TestResult.POSITIVE ||
                          tr.SyphilisResult == TestResult.POSITIVE ||
                          tr.IrregularAntibody == TestResult.POSITIVE))
            .Select(tr => tr.BagId)
            .Distinct()
            .ToHashSetAsync();

        var discardReturnBagIds = await _context.BloodReturns
            .AsNoTracking()
            .Where(br => br.FinalAction == ReturnFinalAction.DISCARD &&
                         br.Allocation != null &&
                         bagIds.Contains(br.Allocation.BagId))
            .Select(br => br.Allocation!.BagId)
            .Distinct()
            .ToHashSetAsync();

        var bagTransitions = new List<(BloodBag Bag, BagStatus FromStatus, BagStatus ToStatus)>();
        var revertedCount = 0;
        var keptLockedCount = 0;

        foreach (var item in record.Items)
        {
            var bag = item.BloodBag;
            if (bag == null) continue;

            var isExpired = bag.ExpiredAt <= now;
            var hasFailedLab = failedLabBagIds.Contains(bag.BagId) ||
                               (bag.ParentBagId.HasValue && failedLabBagIds.Contains(bag.ParentBagId.Value));
            var hasDiscardReturn = discardReturnBagIds.Contains(bag.BagId);

            if (isExpired || hasFailedLab || hasDiscardReturn)
            {
                var currentStatus = bag.Status;
                bag.Status = BagStatus.LOCKED;
                if (string.IsNullOrWhiteSpace(bag.DiscardReason))
                {
                    bag.DiscardReason = hasFailedLab
                        ? "TTI_POSITIVE"
                        : hasDiscardReturn
                            ? "RETURN_DISCARD"
                            : "EXPIRED";
                }

                keptLockedCount++;
                if (currentStatus != BagStatus.LOCKED)
                {
                    bagTransitions.Add((bag, currentStatus, BagStatus.LOCKED));
                }
            }
            else
            {
                var currentStatus = bag.Status;
                bag.Status = item.PreviousStatus;
                revertedCount++;
                if (currentStatus != item.PreviousStatus)
                {
                    bagTransitions.Add((bag, currentStatus, item.PreviousStatus));
                }
            }
        }

        return (bagTransitions, revertedCount, keptLockedCount);
    }

    public async Task<PagedResult<DisposalCandidateDto>> GetDisposalCandidatesAsync(DisposalCandidateFilterDto filter)
    {
        if (filter.PageNumber < 1)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Số trang (pageNumber) phải lớn hơn hoặc bằng 1.");
        }

        if (filter.PageSize < 1 || filter.PageSize > 100)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Kích thước trang (pageSize) phải nằm trong khoảng từ 1 đến 100.");
        }

        var activeBagIds = _context.BloodDisposalItems
            .Where(i => i.DisposalRecord != null &&
                        (i.DisposalRecord.Status == DisposalStatus.PENDING_APPROVAL ||
                         i.DisposalRecord.Status == DisposalStatus.APPROVED))
            .Select(i => i.BagId);

        var pendingReturnBagIds = _context.BloodReturns
            .Where(br => br.FinalAction == ReturnFinalAction.PENDING_INSPECTION && br.Allocation != null)
            .Select(br => br.Allocation!.BagId);

        var query = _context.BloodBags
            .AsNoTracking()
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .Where(b => b.Status == BagStatus.LOCKED &&
                        !activeBagIds.Contains(b.BagId) &&
                        !pendingReturnBagIds.Contains(b.BagId));

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(b => EF.Functions.ILike(b.Barcode, $"%{kw}%"));
        }

        var totalCount = await query.CountAsync();

        var bags = await query
            .OrderBy(b => b.CollectedAt)
            .ThenBy(b => b.BagId)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var items = bags.Select(b => new DisposalCandidateDto
        {
            BagId = b.BagId,
            Barcode = b.Barcode,
            BloodGroup = InventoryProcessing.FormatBloodGroup(b.BloodType, b.RhFactor),
            ComponentTypeCode = b.ComponentType?.TypeCode.ToString() ?? string.Empty,
            ComponentTypeName = b.ComponentType?.TypeName ?? string.Empty,
            VolumeMl = b.VolumeMl,
            StorageLocationName = b.Location != null ? $"{b.Location.RefrigeratorName} - {b.Location.ShelfNumber}" : null,
            CollectedAt = b.CollectedAt,
            ExpiredAt = b.ExpiredAt,
            DiscardReason = b.DiscardReason
        }).ToList();

        return new PagedResult<DisposalCandidateDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<DisposalDetailDto> ExecuteDisposalAsync(Guid id, ExecuteDisposalRequest request, Guid userId, string? ipAddress)
    {
        if (id == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã biên bản đề xuất tiêu hủy không hợp lệ.");
        }

        if (request == null || !request.DisposalMethod.HasValue || !Enum.IsDefined(request.DisposalMethod.Value))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vui lòng chọn phương pháp tiêu hủy hợp lệ.");
        }

        var witnessName = request.WitnessName?.Trim();
        if (string.IsNullOrWhiteSpace(witnessName))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vui lòng nhập họ tên người chứng kiến tiêu hủy.");
        }

        if (witnessName.Length > 150)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Tên người chứng kiến không được vượt quá 150 ký tự.");
        }

        var wasteHandoverDocNo = string.IsNullOrWhiteSpace(request.WasteHandoverDocNo)
            ? null
            : request.WasteHandoverDocNo.Trim();

        if (wasteHandoverDocNo is { Length: > 100 })
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Số biên bản bàn giao chất thải y tế không được vượt quá 100 ký tự.");
        }

        if (request.DisposalMethod.Value == DisposalMethod.LICENSED_CONTRACTOR && string.IsNullOrWhiteSpace(wasteHandoverDocNo))
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                "Vui lòng nhập số biên bản bàn giao chất thải y tế khi chọn phương pháp bàn giao đơn vị xử lý.");
        }

        var executionNotes = string.IsNullOrWhiteSpace(request.ExecutionNotes)
            ? null
            : request.ExecutionNotes.Trim();

        if (executionNotes is { Length: > 500 })
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Ghi chú thực thi không được vượt quá 500 ký tự.");
        }

        var record = await _context.BloodDisposalRecords
            .Include(r => r.Items)
                .ThenInclude(i => i.BloodBag)
            .FirstOrDefaultAsync(r => r.DisposalId == id);

        if (record == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy biên bản đề xuất tiêu hủy với mã #{id}.");
        }

        if (record.Status != DisposalStatus.APPROVED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Biên bản đang ở trạng thái '{record.Status}'. Chỉ có thể xác nhận tiêu hủy khi biên bản đã được phê duyệt (APPROVED).");
        }

        var now = DateTime.UtcNow;
        var method = request.DisposalMethod.Value;
        var methodText = BloodDisposalMappings.FormatDisposalMethodText(method);

        using var transaction = await _context.Database.BeginTransactionAsync();

        record.Status = DisposalStatus.DISPOSED;
        record.DisposedBy = userId;
        record.DisposedAt = now;
        record.DisposalMethod = method;
        record.WitnessName = witnessName;
        record.WasteHandoverDocNo = wasteHandoverDocNo;
        record.ExecutionNotes = executionNotes;

        var bagTransitions = new List<(BloodBag Bag, BagStatus FromStatus, BagStatus ToStatus)>();

        foreach (var item in record.Items)
        {
            if (item.BloodBag == null) continue;
            var prevStatus = item.BloodBag.Status;
            item.BloodBag.Status = BagStatus.DISCARDED;
            item.BloodBag.LocationId = null;
            if (string.IsNullOrWhiteSpace(item.BloodBag.DiscardReason))
            {
                item.BloodBag.DiscardReason = BloodDisposalMappings.FormatDisposalReasonText(record.Reason);
            }
            bagTransitions.Add((item.BloodBag, prevStatus, BagStatus.DISCARDED));
        }

        var disposedVolumeMl = record.Items.Sum(i => i.BloodBag?.VolumeMl ?? 0);
        var docSuffix = string.IsNullOrWhiteSpace(wasteHandoverDocNo) ? string.Empty : $", Số BB chất thải: {wasteHandoverDocNo}";
        var auditLog = new AuditLog
        {
            TableName = "blood_disposal_records",
            RecordId = record.DisposalId,
            ActionType = ActionType.STATUS_CHANGE,
            OldState = JsonSerializer.Serialize(new { status = DisposalStatus.APPROVED.ToString() }),
            NewState = JsonSerializer.Serialize(new
            {
                status = record.Status.ToString(),
                disposedBy = userId,
                disposedAt = now,
                disposalMethod = method.ToString(),
                disposalMethodText = methodText,
                witnessName,
                wasteHandoverDocNo,
                executionNotes,
                totalBags = record.Items.Count,
                totalVolumeMl = disposedVolumeMl
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = AuditLogHelper.TruncateSafe(
                $"Xác nhận đã tiêu hủy vật lý biên bản {record.DisposalCode}. {record.Items.Count} túi máu ({disposedVolumeMl} ml) chuyển sang DISCARDED. Phương pháp: {methodText}, Chứng kiến: {witnessName}{docSuffix}.")
                ?? $"Xác nhận đã tiêu hủy vật lý biên bản {record.DisposalCode}.",
            CreatedAt = now
        };

        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        AddBagStatusLogs(
            bagTransitions,
            userId,
            auditLog.LogId,
            $"Tiêu hủy vật lý theo biên bản {record.DisposalCode} ({BloodDisposalMappings.FormatDisposalReasonText(record.Reason)} - {methodText}, Chứng kiến: {witnessName}{docSuffix}).",
            now);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return await GetDisposalByIdAsync(record.DisposalId);
    }

    private void AddBagStatusLogs(
        IEnumerable<(BloodBag Bag, BagStatus FromStatus, BagStatus ToStatus)> transitions,
        Guid userId,
        Guid auditLogId,
        string note,
        DateTime nowUtc)
    {
        var truncatedNote = AuditLogHelper.TruncateSafe(note) ?? string.Empty;
        foreach (var (bag, fromStatus, toStatus) in transitions)
        {
            _context.BloodBagStatusLogs.Add(new BloodBagStatusLog
            {
                BagId = bag.BagId,
                FromStatus = fromStatus,
                ToStatus = toStatus,
                PerformedById = userId,
                AuditLogId = auditLogId,
                Notes = truncatedNote,
                CreatedAt = nowUtc
            });
        }
    }
}