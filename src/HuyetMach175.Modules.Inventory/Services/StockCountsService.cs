using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Inventory.DTOs.Common;
using HuyetMach175.Modules.Inventory.DTOs.StockCounts;
using HuyetMach175.Modules.Inventory.Mappings;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Inventory.Services;

public class StockCountsService : IStockCountsService
{
    private readonly ApplicationDbContext _context;

    public StockCountsService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<StockCountSessionSummaryDto>> GetSessionsAsync(
        Guid? locationId,
        string? status,
        int pageNumber,
        int pageSize)
    {
        if (pageNumber < 1)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Số trang phải lớn hơn hoặc bằng 1.");
        }

        var clampedSize = Math.Clamp(pageSize <= 0 ? 20 : pageSize, 1, 100);

        var query = _context.StockCountSessions
            .AsNoTracking()
            .Include(s => s.Location)
            .Include(s => s.StartedByUser)
            .Include(s => s.CompletedByUser)
            .Include(s => s.Items)
            .AsQueryable();

        if (locationId.HasValue)
        {
            query = query.Where(s => s.LocationId == locationId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<StockCountStatus>(status.Trim(), true, out var parsed))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Trạng thái phiên kiểm kê '{status}' không hợp lệ.");
            }
            query = query.Where(s => s.Status == parsed);
        }

        var totalCount = await query.CountAsync();

        var sessions = await query
            .OrderBy(s => s.Status == StockCountStatus.IN_PROGRESS ? 0 : 1)
            .ThenByDescending(s => s.StartedAt)
            .Skip((pageNumber - 1) * clampedSize)
            .Take(clampedSize)
            .ToListAsync();

        return new PagedResult<StockCountSessionSummaryDto>
        {
            Items = sessions.Select(ToSummaryDto).ToList(),
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = clampedSize
        };
    }

    public async Task<StockCountSessionDetailDto> GetSessionByIdAsync(Guid stockCountId)
    {
        var session = await LoadSessionDetailEntityAsync(stockCountId, asNoTracking: true);
        if (session == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên kiểm kê #{stockCountId}.");
        }

        return ToDetailDto(session);
    }

    public async Task<StockCountSessionDetailDto> CreateSessionAsync(
        CreateStockCountSessionRequest request,
        Guid userId,
        string? ipAddress)
    {
        StorageLocation? targetLocation = null;
        if (request.LocationId.HasValue)
        {
            targetLocation = await _context.StorageLocations
                .AsNoTracking()
                .FirstOrDefaultAsync(l => l.LocationId == request.LocationId.Value);

            if (targetLocation == null)
            {
                throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ #{request.LocationId.Value}.");
            }
        }

        var hasActiveSameScope = await _context.StockCountSessions.AnyAsync(s =>
            s.Status == StockCountStatus.IN_PROGRESS &&
            s.LocationId == request.LocationId);

        if (hasActiveSameScope)
        {
            var scopeName = targetLocation != null
                ? $"{targetLocation.RefrigeratorName} - {targetLocation.ShelfNumber}"
                : "Toàn bộ kho máu";
            throw new HttpException(
                StatusCodes.Status409Conflict,
                $"Đang có một phiên kiểm kê chưa hoàn tất cho phạm vi '{scopeName}'. Vui lòng tiếp tục hoặc đóng phiên đang mở trước khi tạo mới.");
        }

        var now = DateTime.UtcNow;
        var activeStatuses = BloodComponentStorageRules.ActiveStorageStatuses;
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

        var sessionId = await PostgresExceptionHelper.ExecuteWithUniqueRetryAsync(
            _context,
            async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                var sessionCode = await GenerateSessionCodeAsync(now);

                var expectedBagsQuery = _context.BloodBags
                    .AsNoTracking()
                    .Where(b => activeStatuses.Contains(b.Status));

                expectedBagsQuery = request.LocationId.HasValue
                    ? expectedBagsQuery.Where(b => b.LocationId == request.LocationId.Value)
                    : expectedBagsQuery.Where(b => b.LocationId != null);

                var expectedBags = await expectedBagsQuery
                    .OrderBy(b => b.Barcode)
                    .Select(b => new { b.BagId, b.Barcode, b.LocationId })
                    .ToListAsync();

                var session = new StockCountSession
                {
                    SessionCode = sessionCode,
                    LocationId = request.LocationId,
                    Status = StockCountStatus.IN_PROGRESS,
                    ExpectedBagsCount = expectedBags.Count,
                    ScannedBagsCount = 0,
                    MatchedBagsCount = 0,
                    MissingBagsCount = expectedBags.Count,
                    UnexpectedBagsCount = 0,
                    Notes = notes,
                    StartedBy = userId,
                    StartedAt = now
                };

                _context.StockCountSessions.Add(session);

                foreach (var bag in expectedBags)
                {
                    _context.StockCountItems.Add(new StockCountItem
                    {
                        StockCountId = session.StockCountId,
                        BagId = bag.BagId,
                        Barcode = bag.Barcode,
                        ExpectedLocationId = bag.LocationId,
                        MatchStatus = StockCountItemMatchStatus.MISSING
                    });
                }

                var scopeLabel = targetLocation != null
                    ? $"{targetLocation.RefrigeratorName} - {targetLocation.ShelfNumber}"
                    : "Toàn bộ kho máu";

                _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
                    "stock_count_sessions",
                    session.StockCountId,
                    ActionType.INSERT,
                    new { },
                    new
                    {
                        sessionCode,
                        locationId = request.LocationId,
                        scope = scopeLabel,
                        expectedBagsCount = expectedBags.Count
                    },
                    userId,
                    $"Mở phiên kiểm kê tồn kho {sessionCode} ({scopeLabel}) với {expectedBags.Count} túi dự kiến.",
                    ipAddress,
                    now));

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return session.StockCountId;
            },
            "Không thể sinh mã phiên kiểm kê do nhiều yêu cầu đồng thời. Vui lòng thử lại.");

        var loaded = await LoadSessionDetailEntityAsync(sessionId, asNoTracking: true);
        return ToDetailDto(loaded!, $"Đã mở phiên kiểm kê {loaded!.SessionCode} với {loaded.ExpectedBagsCount} túi dự kiến.");
    }

    public async Task<ScanStockCountResultDto> ScanBarcodeAsync(
        Guid stockCountId,
        ScanStockCountBarcodeRequest request,
        Guid userId,
        string? ipAddress)
    {
        var barcode = request.Barcode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(barcode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vui lòng nhập hoặc quét mã vạch túi máu.");
        }

        var session = await _context.StockCountSessions
            .Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.StockCountId == stockCountId);

        if (session == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên kiểm kê #{stockCountId}.");
        }

        if (session.Status != StockCountStatus.IN_PROGRESS)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Phiên kiểm kê {session.SessionCode} đã kết thúc, không thể quét thêm túi máu.");
        }

        var now = DateTime.UtcNow;
        var noteTrimmed = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

        var existingItem = session.Items
            .FirstOrDefault(i => string.Equals(i.Barcode, barcode, StringComparison.OrdinalIgnoreCase));

        StockCountItem targetItem;
        string feedbackMessage;

        if (existingItem != null)
        {
            if (existingItem.MatchStatus != StockCountItemMatchStatus.MISSING)
            {
                throw new HttpException(StatusCodes.Status409Conflict, $"Túi máu '{existingItem.Barcode}' đã được quét trong phiên kiểm kê này trước đó.");
            }

            existingItem.MatchStatus = StockCountItemMatchStatus.MATCHED;
            existingItem.ActualLocationId = session.LocationId ?? existingItem.ExpectedLocationId;
            existingItem.ScannedAt = now;
            existingItem.ScannedBy = userId;
            if (noteTrimmed != null)
            {
                existingItem.Notes = noteTrimmed;
            }

            targetItem = existingItem;
            feedbackMessage = $"Khớp vị trí: Túi máu {existingItem.Barcode} có mặt đúng theo sổ kho.";
        }
        else
        {
            var matchedBag = await _context.BloodBags
                .AsNoTracking()
                .Include(b => b.Location)
                .FirstOrDefaultAsync(b => EF.Functions.ILike(b.Barcode, barcode));

            var activeStatuses = BloodComponentStorageRules.ActiveStorageStatuses;
            var isStoredElsewhere = matchedBag != null &&
                activeStatuses.Contains(matchedBag.Status) &&
                session.LocationId.HasValue &&
                matchedBag.LocationId != session.LocationId;

            if (isStoredElsewhere && matchedBag != null)
            {
                var recordedLoc = matchedBag.Location != null
                    ? $"{matchedBag.Location.RefrigeratorName} - {matchedBag.Location.ShelfNumber}"
                    : "Chưa gán tủ";

                targetItem = new StockCountItem
                {
                    StockCountId = session.StockCountId,
                    BagId = matchedBag.BagId,
                    Barcode = matchedBag.Barcode,
                    ExpectedLocationId = matchedBag.LocationId,
                    ActualLocationId = session.LocationId,
                    MatchStatus = StockCountItemMatchStatus.WRONG_LOCATION,
                    ScannedAt = now,
                    ScannedBy = userId,
                    Notes = noteTrimmed ?? AuditLogHelper.TruncateSafe($"Đang khai báo ở '{recordedLoc}' nhưng quét thấy tại tủ đang kiểm kê.", 500)
                };
                feedbackMessage = $"Cảnh báo cất nhầm tủ: Túi {matchedBag.Barcode} đang được khai báo ở '{recordedLoc}'.";
            }
            else
            {
                var defaultNote = matchedBag != null
                    ? $"Trên hệ thống túi đang ở trạng thái '{BloodBagMappings.FormatLifecycleStatusLabel(matchedBag.Status)}', không thuộc tồn kho tủ này."
                    : "Mã vạch không tồn tại trong hệ thống.";

                targetItem = new StockCountItem
                {
                    StockCountId = session.StockCountId,
                    BagId = matchedBag?.BagId,
                    Barcode = matchedBag?.Barcode ?? barcode,
                    ExpectedLocationId = matchedBag?.LocationId,
                    ActualLocationId = session.LocationId,
                    MatchStatus = StockCountItemMatchStatus.UNEXPECTED,
                    ScannedAt = now,
                    ScannedBy = userId,
                    Notes = noteTrimmed ?? AuditLogHelper.TruncateSafe(defaultNote, 500)
                };
                feedbackMessage = $"Cảnh báo ngoài danh sách: {targetItem.Barcode} - {defaultNote}";
            }

            session.Items.Add(targetItem);
            _context.StockCountItems.Add(targetItem);
        }

        RecalculateCounters(session);
        await _context.SaveChangesAsync();

        var loaded = await LoadSessionDetailEntityAsync(session.StockCountId, asNoTracking: true);
        var detailDto = ToDetailDto(loaded!);
        var scannedDto = detailDto.Items.First(i => i.ItemId == targetItem.ItemId);

        return new ScanStockCountResultDto
        {
            ScannedItem = scannedDto,
            Session = detailDto,
            Message = feedbackMessage
        };
    }

    public async Task<StockCountSessionDetailDto> RemoveUnexpectedItemAsync(
        Guid stockCountId,
        Guid itemId,
        Guid userId,
        string? ipAddress)
    {
        var session = await _context.StockCountSessions
            .Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.StockCountId == stockCountId);

        if (session == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên kiểm kê #{stockCountId}.");
        }

        if (session.Status != StockCountStatus.IN_PROGRESS)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Phiên kiểm kê {session.SessionCode} đã kết thúc, không thể xóa dòng đối soát.");
        }

        var item = session.Items.FirstOrDefault(i => i.ItemId == itemId);
        if (item == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy dòng túi máu trong phiên kiểm kê này.");
        }

        if (item.MatchStatus is not (StockCountItemMatchStatus.UNEXPECTED or StockCountItemMatchStatus.WRONG_LOCATION))
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Chỉ được phép xóa các dòng quét nhầm thuộc nhóm Cất nhầm tủ hoặc Ngoài danh sách.");
        }

        var removedBarcode = item.Barcode;
        var removedStatus = item.MatchStatus;
        session.Items.Remove(item);
        _context.StockCountItems.Remove(item);

        RecalculateCounters(session);

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "stock_count_items",
            itemId,
            ActionType.DELETE,
            new { sessionCode = session.SessionCode, barcode = removedBarcode, matchStatus = removedStatus.ToString() },
            new { removed = true },
            userId,
            $"Xóa dòng quét nhầm '{removedBarcode}' khỏi phiên kiểm kê {session.SessionCode}.",
            ipAddress,
            DateTime.UtcNow));

        await _context.SaveChangesAsync();

        var loaded = await LoadSessionDetailEntityAsync(session.StockCountId, asNoTracking: true);
        return ToDetailDto(loaded!, $"Đã xóa dòng quét nhầm '{removedBarcode}' khỏi phiên kiểm kê.");
    }

    public async Task<StockCountSessionDetailDto> CompleteSessionAsync(
        Guid stockCountId,
        CloseStockCountSessionRequest request,
        Guid userId,
        string? ipAddress)
    {
        return await CloseSessionInternalAsync(stockCountId, StockCountStatus.COMPLETED, request, userId, ipAddress);
    }

    public async Task<StockCountSessionDetailDto> CancelSessionAsync(
        Guid stockCountId,
        CloseStockCountSessionRequest request,
        Guid userId,
        string? ipAddress)
    {
        return await CloseSessionInternalAsync(stockCountId, StockCountStatus.CANCELLED, request, userId, ipAddress);
    }

    private async Task<StockCountSessionDetailDto> CloseSessionInternalAsync(
        Guid stockCountId,
        StockCountStatus targetStatus,
        CloseStockCountSessionRequest request,
        Guid userId,
        string? ipAddress)
    {
        var session = await _context.StockCountSessions
            .Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.StockCountId == stockCountId);

        if (session == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiên kiểm kê #{stockCountId}.");
        }

        if (session.Status != StockCountStatus.IN_PROGRESS)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Phiên kiểm kê {session.SessionCode} đã được đóng trước đó.");
        }

        var now = DateTime.UtcNow;
        RecalculateCounters(session);

        session.Status = targetStatus;
        session.CompletedBy = userId;
        session.CompletedAt = now;
        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            session.Notes = string.IsNullOrWhiteSpace(session.Notes)
                ? request.Notes.Trim()
                : AuditLogHelper.TruncateSafe($"{session.Notes} | {request.Notes.Trim()}", 500);
        }

        var wrongLocCount = session.Items.Count(i => i.MatchStatus == StockCountItemMatchStatus.WRONG_LOCATION);
        var unexpectedOnlyCount = session.Items.Count(i => i.MatchStatus == StockCountItemMatchStatus.UNEXPECTED);

        var reason = targetStatus == StockCountStatus.COMPLETED
            ? $"Chốt biên bản kiểm kê {session.SessionCode}: Khớp {session.MatchedBagsCount}/{session.ExpectedBagsCount}, Thiếu {session.MissingBagsCount}, Nhầm tủ {wrongLocCount}, Ngoài DS {unexpectedOnlyCount}."
            : $"Hủy phiên kiểm kê {session.SessionCode}.";

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "stock_count_sessions",
            session.StockCountId,
            ActionType.STATUS_CHANGE,
            new { status = StockCountStatus.IN_PROGRESS.ToString() },
            new
            {
                status = targetStatus.ToString(),
                expected = session.ExpectedBagsCount,
                matched = session.MatchedBagsCount,
                missing = session.MissingBagsCount,
                wrongLocation = wrongLocCount,
                unexpected = unexpectedOnlyCount
            },
            userId,
            AuditLogHelper.TruncateSafe(reason),
            ipAddress,
            now));

        await _context.SaveChangesAsync();

        var loaded = await LoadSessionDetailEntityAsync(session.StockCountId, asNoTracking: true);
        var msg = targetStatus == StockCountStatus.COMPLETED
            ? $"Đã chốt và lưu biên bản kiểm kê {session.SessionCode}."
            : $"Đã hủy phiên kiểm kê {session.SessionCode}.";

        return ToDetailDto(loaded!, msg);
    }

    private async Task<StockCountSession?> LoadSessionDetailEntityAsync(Guid stockCountId, bool asNoTracking)
    {
        var query = _context.StockCountSessions.AsQueryable();
        if (asNoTracking)
        {
            query = query.AsNoTracking();
        }

        return await query
            .Include(s => s.Location)
            .Include(s => s.StartedByUser)
            .Include(s => s.CompletedByUser)
            .Include(s => s.Items)
                .ThenInclude(i => i.BloodBag)
                    .ThenInclude(b => b!.ComponentType)
            .Include(s => s.Items)
                .ThenInclude(i => i.ExpectedLocation)
            .Include(s => s.Items)
                .ThenInclude(i => i.ActualLocation)
            .Include(s => s.Items)
                .ThenInclude(i => i.ScannedByUser)
            .FirstOrDefaultAsync(s => s.StockCountId == stockCountId);
    }

    private static void RecalculateCounters(StockCountSession session)
    {
        session.MatchedBagsCount = session.Items.Count(i => i.MatchStatus == StockCountItemMatchStatus.MATCHED);
        session.MissingBagsCount = session.Items.Count(i => i.MatchStatus == StockCountItemMatchStatus.MISSING);
        session.UnexpectedBagsCount = session.Items.Count(i =>
            i.MatchStatus == StockCountItemMatchStatus.UNEXPECTED ||
            i.MatchStatus == StockCountItemMatchStatus.WRONG_LOCATION);
        session.ScannedBagsCount = session.Items.Count(i => i.ScannedAt.HasValue);
    }

    private async Task<string> GenerateSessionCodeAsync(DateTime nowUtc)
    {
        var localDate = VietnamClock.ConvertUtcToVietnam(nowUtc);
        var prefix = $"STK-{localDate:yyyyMMdd}-";

        var existingCodes = await _context.StockCountSessions
            .Where(s => s.SessionCode.StartsWith(prefix))
            .Select(s => s.SessionCode)
            .ToListAsync();

        var maxSeq = 0;
        foreach (var code in existingCodes)
        {
            var suffix = code[prefix.Length..];
            if (int.TryParse(suffix, out var parsed) && parsed > maxSeq)
            {
                maxSeq = parsed;
            }
        }

        var seq = maxSeq + 1;
        var candidate = $"{prefix}{seq:D4}";
        while (await _context.StockCountSessions.AnyAsync(s => s.SessionCode == candidate))
        {
            seq++;
            candidate = $"{prefix}{seq:D4}";
        }

        return candidate;
    }

    private static StockCountSessionSummaryDto ToSummaryDto(StockCountSession s)
    {
        var wrongLoc = s.Items.Count(i => i.MatchStatus == StockCountItemMatchStatus.WRONG_LOCATION);
        var unexpectedOnly = s.Items.Count(i => i.MatchStatus == StockCountItemMatchStatus.UNEXPECTED);

        return new StockCountSessionSummaryDto
        {
            StockCountId = s.StockCountId,
            SessionCode = s.SessionCode,
            LocationId = s.LocationId,
            LocationName = s.Location != null
                ? $"{s.Location.RefrigeratorName} - {s.Location.ShelfNumber}"
                : "Toàn bộ kho máu",
            Status = s.Status,
            ExpectedBagsCount = s.ExpectedBagsCount,
            ScannedBagsCount = s.ScannedBagsCount,
            MatchedBagsCount = s.MatchedBagsCount,
            MissingBagsCount = s.MissingBagsCount,
            WrongLocationBagsCount = wrongLoc,
            UnexpectedBagsCount = unexpectedOnly,
            Notes = s.Notes,
            StartedBy = s.StartedBy,
            StartedByName = s.StartedByUser?.FullName ?? $"NV #{s.StartedBy}",
            StartedAt = s.StartedAt,
            CompletedBy = s.CompletedBy,
            CompletedByName = s.CompletedByUser?.FullName,
            CompletedAt = s.CompletedAt
        };
    }

    private static StockCountSessionDetailDto ToDetailDto(StockCountSession s, string? message = null)
    {
        var summary = ToSummaryDto(s);
        var items = s.Items
            .OrderBy(i => i.MatchStatus switch
            {
                StockCountItemMatchStatus.UNEXPECTED => 0,
                StockCountItemMatchStatus.WRONG_LOCATION => 1,
                StockCountItemMatchStatus.MISSING => 2,
                StockCountItemMatchStatus.MATCHED => 3,
                _ => 4
            })
            .ThenBy(i => i.Barcode)
            .Select(i => new StockCountItemDto
            {
                ItemId = i.ItemId,
                BagId = i.BagId,
                Barcode = i.Barcode,
                BloodGroup = i.BloodBag != null
                    ? BloodBagMappings.FormatBloodGroup(i.BloodBag.BloodType, i.BloodBag.RhFactor)
                    : null,
                ComponentTypeName = i.BloodBag?.ComponentType?.TypeName,
                VolumeMl = i.BloodBag?.VolumeMl,
                BagStatus = i.BloodBag != null
                    ? BloodBagMappings.FormatLifecycleStatusLabel(i.BloodBag.Status)
                    : null,
                ExpectedLocationId = i.ExpectedLocationId,
                ExpectedLocationName = i.ExpectedLocation != null
                    ? $"{i.ExpectedLocation.RefrigeratorName} - {i.ExpectedLocation.ShelfNumber}"
                    : null,
                ActualLocationId = i.ActualLocationId,
                ActualLocationName = i.ActualLocation != null
                    ? $"{i.ActualLocation.RefrigeratorName} - {i.ActualLocation.ShelfNumber}"
                    : null,
                MatchStatus = i.MatchStatus,
                ScannedAt = i.ScannedAt,
                ScannedByName = i.ScannedByUser?.FullName,
                Notes = i.Notes
            })
            .ToList();

        return new StockCountSessionDetailDto
        {
            StockCountId = summary.StockCountId,
            SessionCode = summary.SessionCode,
            LocationId = summary.LocationId,
            LocationName = summary.LocationName,
            Status = summary.Status,
            ExpectedBagsCount = summary.ExpectedBagsCount,
            ScannedBagsCount = summary.ScannedBagsCount,
            MatchedBagsCount = summary.MatchedBagsCount,
            MissingBagsCount = summary.MissingBagsCount,
            WrongLocationBagsCount = summary.WrongLocationBagsCount,
            UnexpectedBagsCount = summary.UnexpectedBagsCount,
            Notes = summary.Notes,
            StartedBy = summary.StartedBy,
            StartedByName = summary.StartedByName,
            StartedAt = summary.StartedAt,
            CompletedBy = summary.CompletedBy,
            CompletedByName = summary.CompletedByName,
            CompletedAt = summary.CompletedAt,
            Items = items,
            Message = message
        };
    }
}
