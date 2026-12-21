using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Clinical.DTOs.BloodReturns;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Clinical.Processing;

public static class BloodReturnProcessing
{
    public static async Task<string> GenerateReturnCodeAsync(ApplicationDbContext context, DateTime nowUtc)
    {
        var localDate = VietnamClock.ConvertUtcToVietnam(nowUtc);
        var prefix = $"HT-{localDate:yyMMdd}-";

        var countToday = await context.BloodReturns
            .CountAsync(r => r.ReturnCode.StartsWith(prefix));
        var seq = countToday + 1;
        var returnCode = $"{prefix}{seq:D3}";

        while (await context.BloodReturns.AnyAsync(r => r.ReturnCode == returnCode))
        {
            seq++;
            returnCode = $"{prefix}{seq:D3}";
        }

        return returnCode;
    }

    public static async Task<string> GenerateReturnBatchCodeAsync(ApplicationDbContext context, DateTime nowUtc)
    {
        var localDate = VietnamClock.ConvertUtcToVietnam(nowUtc);
        var prefix = $"LOT-RT-{localDate:yyyyMMdd}-";

        var existingCodes = await context.BloodReturnBatches
            .Where(b => b.BatchCode.StartsWith(prefix))
            .Select(b => b.BatchCode)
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
        var batchCode = $"{prefix}{seq:D4}";

        while (await context.BloodReturnBatches.AnyAsync(b => b.BatchCode == batchCode))
        {
            seq++;
            batchCode = $"{prefix}{seq:D4}";
        }

        return batchCode;
    }

    public static (string ReturnReason, List<string> FailedChecklistFlags) ValidateCreateReturnInput(CreateBloodReturnRequest request)
    {
        if (request.AllocationId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã phân bổ (allocationId) không hợp lệ.");
        }

        var returnReason = request.ReturnReason?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(returnReason))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lý do hoàn trả (returnReason) không được để trống.");
        }

        if (returnReason.Length > 255)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Lý do hoàn trả không được vượt quá 255 ký tự.");
        }

        if (request.Checklist == null)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Bảng kiểm điều kiện hoàn trả (checklist) không được để trống.");
        }

        return (returnReason, GetFailedCreateChecklistCriteria(request.Checklist));
    }

    public const int DefaultMaxOutsideMinutesForRestock = 30;

    public static DateTime ResolveBbnkReceivedAt(BloodReturn bloodReturn, DateTime nowUtc) =>
        bloodReturn.BloodReturnBatch?.ReceivedAt ?? nowUtc;

    public static double? CalculateOutsideMinutes(DateTime? issuedAtUtc, DateTime receivedAtUtc) =>
        issuedAtUtc.HasValue
            ? Math.Round(Math.Max(0, (receivedAtUtc - issuedAtUtc.Value).TotalMinutes), 1)
            : null;

    public static List<string> EvaluateRestockEligibility(
        BloodBag bag,
        int previousRestockCount,
        DateTime nowUtc,
        DateTime? issuedAtUtc = null,
        DateTime? receivedAtUtc = null)
    {
        var reasons = new List<string>();
        var componentType = bag.ComponentType;

        if (bag.ExpiredAt <= nowUtc)
        {
            reasons.Add($"Túi máu đã hết hạn sử dụng vào {VietnamClock.ConvertUtcToVietnam(bag.ExpiredAt):dd/MM/yyyy HH:mm} VN.");
        }

        if (componentType != null && !componentType.AllowRestock)
        {
            reasons.Add($"Chế phẩm {componentType.TypeName} ({componentType.TypeCode}) không được phép tái nhập kho theo cấu hình.");
        }

        var maxRestockCount = componentType?.MaxRestockCount ?? 1;
        if (previousRestockCount >= maxRestockCount)
        {
            reasons.Add($"Túi máu đã tái nhập kho {previousRestockCount}/{maxRestockCount} lần, vượt giới hạn cho phép.");
        }

        if (issuedAtUtc.HasValue && (componentType == null || componentType.AllowRestock))
        {
            var effectiveReceivedAt = receivedAtUtc ?? nowUtc;
            var maxOutsideMinutes = componentType?.MaxOutsideMinutesForRestock ?? DefaultMaxOutsideMinutesForRestock;
            var outsideMinutes = (effectiveReceivedAt - issuedAtUtc.Value).TotalMinutes;
            if (outsideMinutes > maxOutsideMinutes)
            {
                reasons.Add($"Túi máu đã ở ngoài kho {Math.Round(outsideMinutes, 1):0.#} phút (vượt giới hạn tối đa {maxOutsideMinutes} phút).");
            }
        }

        return reasons;
    }

    public static async Task<int> CountPreviousRestocksAsync(ApplicationDbContext context, Guid bagId)
    {
        return await context.BloodReturns
            .AsNoTracking()
            .CountAsync(br =>
                br.Allocation != null &&
                br.Allocation.BagId == bagId &&
                br.FinalAction == ReturnFinalAction.RESTOCK);
    }

    public static async Task<Dictionary<Guid, int>> CountPreviousRestocksByBagIdsAsync(ApplicationDbContext context, IEnumerable<Guid> bagIds)
    {
        var idList = bagIds.Distinct().ToList();
        if (idList.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        return await context.BloodReturns
            .AsNoTracking()
            .Where(br =>
                br.Allocation != null &&
                idList.Contains(br.Allocation.BagId) &&
                br.FinalAction == ReturnFinalAction.RESTOCK)
            .GroupBy(br => br.Allocation!.BagId)
            .Select(g => new { BagId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BagId, x => x.Count);
    }

    public static async Task<Dictionary<Guid, List<string>>> GetClinicalChecklistWarningsAsync(
        ApplicationDbContext context,
        IEnumerable<Guid> returnIds)
    {
        var idList = returnIds.Distinct().ToList();
        if (idList.Count == 0)
        {
            return new Dictionary<Guid, List<string>>();
        }

        var logs = await context.AuditLogs
            .AsNoTracking()
            .Where(a =>
                a.TableName == "blood_returns" &&
                a.ActionType == ActionType.INSERT &&
                idList.Contains(a.RecordId) &&
                a.NewState != null)
            .OrderByDescending(a => a.LogId)
            .Select(a => new { a.RecordId, a.NewState })
            .ToListAsync();

        var result = new Dictionary<Guid, List<string>>();
        foreach (var log in logs)
        {
            if (result.ContainsKey(log.RecordId))
            {
                continue;
            }

            result[log.RecordId] = ExtractFailedChecklistFlags(log.NewState);
        }

        return result;
    }

    public static void ValidateAllocationForReturn(BloodAllocation? allocation, Guid allocationId, User currentUser)
    {
        if (allocation == null || allocation.Bag == null || allocation.Request == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy lượt phân bổ túi máu #{allocationId}.");
        }

        BloodRequestProcessing.EnsureSameDepartmentAccess(
            currentUser,
            allocation.Request,
            "Bạn chỉ có quyền lập phiếu hoàn trả cho túi máu thuộc khoa của mình.");

        var activeReturn = allocation.BloodReturns
            .FirstOrDefault(r => r.FinalAction != ReturnFinalAction.CANCELLED);

        if (activeReturn != null)
        {
            var returnLabel = !string.IsNullOrWhiteSpace(activeReturn.ReturnCode)
                ? activeReturn.ReturnCode
                : activeReturn.ReturnId.ToString();
            throw new HttpException(StatusCodes.Status409Conflict, $"Lượt phân bổ của túi {allocation.Bag.Barcode} đã được lập phiếu hoàn trả trước đó ({returnLabel}).");
        }

        if (allocation.Bag.Status == BagStatus.TRANSFUSED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu {allocation.Bag.Barcode} đã được xác nhận truyền cho người bệnh (TRANSFUSED), không thể lập phiếu hoàn trả.");
        }

        if (allocation.Bag.Status != BagStatus.ISSUED ||
            (allocation.Status != AllocationStatus.ISSUED && allocation.Status != AllocationStatus.COMPLETED))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu {allocation.Bag.Barcode} đang ở trạng thái '{allocation.Bag.Status}' (phân bổ '{allocation.Status}'), chỉ có thể lập phiếu hoàn trả cho túi đã xuất kho.");
        }
    }

    public static void ValidatePendingReturnForInspection(BloodReturn? bloodReturn, Guid returnId, string notLockedMessage)
    {
        if (bloodReturn == null || bloodReturn.Allocation == null || bloodReturn.Allocation.Bag == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy phiếu hoàn trả #{returnId}.");
        }

        var returnLabel = !string.IsNullOrWhiteSpace(bloodReturn.ReturnCode)
            ? bloodReturn.ReturnCode
            : $"#{returnId}";

        if (bloodReturn.FinalAction == ReturnFinalAction.CANCELLED)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Phiếu hoàn trả {returnLabel} đã được hủy trước đó.");
        }

        if (bloodReturn.FinalAction != ReturnFinalAction.PENDING_INSPECTION)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Phiếu hoàn trả {returnLabel} đã được xử lý trước đó với kết quả '{bloodReturn.FinalAction}'.");
        }

        var bag = bloodReturn.Allocation.Bag;
        if (bag.Status != BagStatus.LOCKED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, notLockedMessage);
        }
    }

    public static async Task<StorageLocation> ValidateRestockTargetLocationAsync(
        ApplicationDbContext context,
        BloodBag bag,
        int previousRestockCount,
        BloodReturnInspectionChecklistDto? checklist,
        Guid? storageLocationId,
        DateTime nowUtc,
        DateTime? issuedAtUtc,
        DateTime receivedAtUtc)
    {
        var componentType = bag.ComponentType;

        if (bag.ExpiredAt <= nowUtc)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu {bag.Barcode} đã hết hạn sử dụng vào {VietnamClock.ConvertUtcToVietnam(bag.ExpiredAt):dd/MM/yyyy HH:mm} VN, không thể tái nhập kho. Vui lòng chọn 'DISCARD'.");
        }

        if (componentType != null && !componentType.AllowRestock)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Chế phẩm {componentType.TypeName} ({componentType.TypeCode}) không được phép tái nhập kho theo cấu hình nghiệp vụ. Vui lòng chọn 'DISCARD'.");
        }

        var maxRestockCount = componentType?.MaxRestockCount ?? 1;
        if (previousRestockCount >= maxRestockCount)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Túi máu {bag.Barcode} đã tái nhập kho {previousRestockCount}/{maxRestockCount} lần, vượt giới hạn cho phép tái nhập kho. Vui lòng chọn 'DISCARD'.");
        }

        if (!issuedAtUtc.HasValue)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Túi máu {bag.Barcode} không có mốc thời gian xuất kho (IssuedAt) hợp lệ để xác minh quy tắc dây chuyền lạnh. Vui lòng chọn 'DISCARD'.");
        }

        var maxOutsideMinutes = componentType?.MaxOutsideMinutesForRestock ?? DefaultMaxOutsideMinutesForRestock;
        var outsideMinutes = (receivedAtUtc - issuedAtUtc.Value).TotalMinutes;
        if (outsideMinutes > maxOutsideMinutes)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Túi máu {bag.Barcode} đã ở ngoài kho {Math.Round(outsideMinutes, 1):0.#} phút (vượt giới hạn tối đa {maxOutsideMinutes} phút theo quy tắc dây chuyền lạnh), không thể tái nhập kho. Vui lòng chọn 'DISCARD'.");
        }

        if (checklist == null)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Bảng kiểm 5 điều kiện bảo quản (checklist) là bắt buộc khi nhập lại kho.");
        }

        var failedCriteria = GetFailedInspectionCriteria(checklist, componentType);
        if (failedCriteria.Count > 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu không đạt đủ 5 điều kiện tái nhập kho: {string.Join("; ", failedCriteria)}.");
        }

        if (!storageLocationId.HasValue || storageLocationId.Value == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vị trí ngăn tủ lưu trữ mới (newStorageLocationId) là bắt buộc khi nhập lại kho.");
        }

        var targetLocation = await context.StorageLocations
            .FirstOrDefaultAsync(l => l.LocationId == storageLocationId.Value);

        if (targetLocation == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ với ID {storageLocationId.Value}.");
        }

        var targetLocationName = $"{targetLocation.RefrigeratorName} - {targetLocation.ShelfNumber}";

        if (!targetLocation.IsActive)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí lưu trữ '{targetLocationName}' đang ngừng hoạt động.");
        }

        if (targetLocation.IsFull)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí lưu trữ '{targetLocationName}' hiện đã đầy.");
        }

        if (targetLocation.MaxCapacity.HasValue)
        {
            var activeStatuses = BloodComponentStorageRules.ActiveStorageStatuses;
            var currentCount = await context.BloodBags.CountAsync(b =>
                b.LocationId == targetLocation.LocationId &&
                b.BagId != bag.BagId &&
                activeStatuses.Contains(b.Status));
            if (currentCount >= targetLocation.MaxCapacity.Value)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Ngăn tủ '{targetLocationName}' đã đạt sức chứa tối đa ({currentCount}/{targetLocation.MaxCapacity.Value} túi). Vui lòng chọn ngăn tủ khác.");
            }
        }

        if (!BloodComponentStorageRules.IsZoneCompatibleWithStatus(targetLocation.Zone, BagStatus.AVAILABLE))
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Vị trí tái nhập kho '{targetLocationName}' thuộc phân khu '{targetLocation.Zone}', bắt buộc phải thuộc phân khu sẵn sàng cấp phát (RELEASED).");
        }

        if (!BloodComponentStorageRules.IsStorageSuitable(componentType, targetLocation.TargetTemperature))
        {
            var componentLabel = componentType?.TypeName ?? componentType?.TypeCode.ToString() ?? "chế phẩm máu";
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Vị trí '{targetLocationName}' ({targetLocation.TargetTemperature:0.#}°C) không phù hợp để bảo quản {componentLabel} (cần {BloodComponentStorageRules.StorageHint(componentType)}).");
        }

        return targetLocation;
    }

    public static async Task<List<string>> GenerateReturnCodesAsync(ApplicationDbContext context, DateTime nowUtc, int count)
    {
        if (count <= 0)
        {
            return new List<string>();
        }

        var localDate = VietnamClock.ConvertUtcToVietnam(nowUtc);
        var prefix = $"HT-{localDate:yyMMdd}-";

        var existingCodes = await context.BloodReturns
            .Where(r => r.ReturnCode.StartsWith(prefix))
            .Select(r => r.ReturnCode)
            .ToListAsync();

        var existingSet = existingCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var maxSeq = 0;
        foreach (var code in existingCodes)
        {
            var suffix = code[prefix.Length..];
            if (int.TryParse(suffix, out var parsed) && parsed > maxSeq)
            {
                maxSeq = parsed;
            }
        }

        var result = new List<string>(count);
        var seq = maxSeq + 1;
        while (result.Count < count)
        {
            var candidate = $"{prefix}{seq:D3}";
            seq++;
            if (existingSet.Add(candidate))
            {
                result.Add(candidate);
            }
        }

        return result;
    }

    public static IQueryable<BloodReturnBatch> BuildReturnBatchDetailQuery(ApplicationDbContext context)
    {
        return context.BloodReturnBatches
            .Include(b => b.Department)
            .Include(b => b.CreatedByUser)
            .Include(b => b.DispatchedByUser)
            .Include(b => b.ReceivedByUser)
            .Include(b => b.Returns)
                .ThenInclude(r => r.Allocation)
                    .ThenInclude(a => a!.Bag)
                        .ThenInclude(bg => bg!.ComponentType)
            .Include(b => b.Returns)
                .ThenInclude(r => r.Allocation)
                    .ThenInclude(a => a!.Request)
                        .ThenInclude(req => req!.Doctor)
                            .ThenInclude(d => d!.Department);
    }

    public static async Task<StorageLocation> ResolveDiscardHoldLocationAsync(ApplicationDbContext context, Guid? requestedLocationId)
    {
        if (!requestedLocationId.HasValue || requestedLocationId.Value == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vị trí ngăn tủ cách ly chờ hủy (newStorageLocationId) thuộc phân khu DISPOSAL_HOLD là bắt buộc khi từ chối tái nhập kho (DISCARD).");
        }

        var requestedLocation = await context.StorageLocations
            .FirstOrDefaultAsync(l => l.LocationId == requestedLocationId.Value);

        if (requestedLocation == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ với ID {requestedLocationId.Value}.");
        }

        var requestedName = $"{requestedLocation.RefrigeratorName} - {requestedLocation.ShelfNumber}";

        if (!requestedLocation.IsActive)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí lưu trữ '{requestedName}' đang ngừng hoạt động.");
        }

        if (requestedLocation.IsFull)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí lưu trữ '{requestedName}' hiện đã đầy.");
        }

        if (!BloodComponentStorageRules.IsZoneCompatibleWithStatus(requestedLocation.Zone, BagStatus.LOCKED))
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Vị trí '{requestedName}' thuộc phân khu '{requestedLocation.Zone}'. Túi máu không đạt hoàn trả bắt buộc đưa vào phân khu cách ly chờ hủy (DISPOSAL_HOLD).");
        }

        return requestedLocation;
    }

    public static async Task<(Guid? LocationId, string? LocationName)> ResolvePreviousLocationAsync(
        ApplicationDbContext context,
        Guid allocationId,
        Guid bagId)
    {
        var previousLocationId = await FindLocationIdInAllocationLogsAsync(context, allocationId)
            ?? await FindLocationIdInHandoverSessionLogsAsync(context, allocationId, bagId);

        if (!previousLocationId.HasValue)
        {
            return (null, null);
        }

        var location = await context.StorageLocations
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.LocationId == previousLocationId.Value);

        var locationName = location != null
            ? $"{location.RefrigeratorName} - {location.ShelfNumber}"
            : null;

        return (previousLocationId, locationName);
    }

    public static string ResolveDiscardReason(ProcessBloodReturnRequest request, string returnReason)
    {
        var explicitReason = request.DiscardReason?.Trim();
        if (!string.IsNullOrWhiteSpace(explicitReason))
        {
            return Truncate255(explicitReason);
        }

        if (request.Checklist != null)
        {
            var failedCriteria = GetFailedInspectionCriteria(request.Checklist);
            if (failedCriteria.Count > 0)
            {
                return Truncate255($"Không đạt kiểm định hoàn trả: {string.Join("; ", failedCriteria)}");
            }
        }

        return Truncate255($"Không đạt kiểm định tái nhập kho ({returnReason})");
    }

    public static string Truncate255(string value)
    {
        return value.Length <= 255 ? value : value[..255];
    }

    private static async Task<Guid?> FindLocationIdInAllocationLogsAsync(ApplicationDbContext context, Guid allocationId)
    {
        var oldStates = await context.AuditLogs
            .AsNoTracking()
            .Where(a =>
                a.TableName == "blood_allocations" &&
                a.RecordId == allocationId &&
                a.ActionType == ActionType.STATUS_CHANGE &&
                a.OldState != null)
            .OrderByDescending(a => a.LogId)
            .Select(a => a.OldState)
            .ToListAsync();

        foreach (var oldState in oldStates)
        {
            if (TryExtractLocationId(oldState, "locationId", out var locId))
            {
                return locId;
            }
        }

        return null;
    }

    private static async Task<Guid?> FindLocationIdInHandoverSessionLogsAsync(ApplicationDbContext context, Guid allocationId, Guid bagId)
    {
        var sessionIds = await context.BloodHandoverSessionItems
            .AsNoTracking()
            .Where(i => i.AllocationId == allocationId && i.BagId == bagId)
            .Select(i => i.HandoverSessionId)
            .ToListAsync();

        if (sessionIds.Count == 0)
        {
            return null;
        }

        var oldStates = await context.AuditLogs
            .AsNoTracking()
            .Where(a =>
                a.TableName == "blood_handover_sessions" &&
                sessionIds.Contains(a.RecordId) &&
                a.ActionType == ActionType.STATUS_CHANGE &&
                a.OldState != null)
            .OrderByDescending(a => a.LogId)
            .Select(a => a.OldState)
            .ToListAsync();

        foreach (var oldState in oldStates)
        {
            if (TryExtractBagLocationFromSessionState(oldState, bagId, out var locId))
            {
                return locId;
            }
        }

        return null;
    }

    private static bool TryExtractLocationId(string? json, string propertyName, out Guid locationId)
    {
        locationId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty(propertyName, out var locProp) &&
                locProp.ValueKind == JsonValueKind.String &&
                locProp.TryGetGuid(out locationId) &&
                locationId != Guid.Empty)
            {
                return true;
            }
        }
        catch (JsonException)
        {
        }

        return false;
    }

    private static bool TryExtractBagLocationFromSessionState(string? json, Guid bagId, out Guid locationId)
    {
        locationId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("bags", out var bagsProp) || bagsProp.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (var bagElement in bagsProp.EnumerateArray())
            {
                if (bagElement.TryGetProperty("bagId", out var idProp) &&
                    idProp.ValueKind == JsonValueKind.String &&
                    idProp.TryGetGuid(out var currentBagId) &&
                    currentBagId == bagId &&
                    bagElement.TryGetProperty("locationId", out var locProp) &&
                    locProp.ValueKind == JsonValueKind.String &&
                    locProp.TryGetGuid(out locationId) &&
                    locationId != Guid.Empty)
                {
                    return true;
                }
            }
        }
        catch (JsonException)
        {
        }

        return false;
    }

    public static List<string> GetFailedCreateChecklistCriteria(BloodReturnChecklistDto checklist, BloodComponentType? componentType = null)
    {
        var outsideMinutes = componentType?.MaxOutsideMinutesForRestock ?? 30;
        var failedCriteria = new List<string>();
        if (!checklist.IsUnusedFullVolume)
        {
            failedCriteria.Add("Chưa sử dụng, còn nguyên thể tích");
        }

        if (!checklist.IsBagIntact)
        {
            failedCriteria.Add("Túi máu còn nguyên vẹn");
        }

        if (!checklist.IsLabelClear)
        {
            failedCriteria.Add("Nhãn mác còn rõ ràng");
        }

        if (!checklist.IsStoredUnder30Mins)
        {
            failedCriteria.Add($"Thời gian ngoài tủ lạnh dưới {outsideMinutes} phút");
        }

        return failedCriteria;
    }

    private static List<string> GetFailedInspectionCriteria(BloodReturnInspectionChecklistDto checklist, BloodComponentType? componentType = null)
    {
        var outsideLimitLabel = componentType?.MaxOutsideMinutesForRestock is int maxMinutes
            ? $"Thời gian ngoài tủ lạnh hợp lệ (<= {maxMinutes} phút)"
            : "Thời gian ngoài tủ lạnh hợp lệ";

        var failed = new List<string>();
        if (!checklist.IsBagIntact)
        {
            failed.Add("Túi máu còn nguyên vẹn");
        }

        if (!checklist.IsLabelClear)
        {
            failed.Add("Nhãn mác còn rõ ràng");
        }

        if (!checklist.IsTempInRange)
        {
            failed.Add("Nhiệt độ bảo quản đạt chuẩn");
        }

        if (!checklist.IsOutsideTimeValid)
        {
            failed.Add(outsideLimitLabel);
        }

        if (!checklist.IsUnusedFullVolume)
        {
            failed.Add("Chưa sử dụng, còn nguyên thể tích");
        }

        return failed;
    }

    private static List<string> ExtractFailedChecklistFlags(string? json)
    {
        var flags = new List<string>();
        if (string.IsNullOrWhiteSpace(json))
        {
            return flags;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("failedChecklistFlags", out var arrProp) || arrProp.ValueKind != JsonValueKind.Array)
            {
                return flags;
            }

            foreach (var item in arrProp.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var text = item.GetString();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        flags.Add(text);
                    }
                }
            }
        }
        catch (JsonException)
        {
        }

        return flags;
    }
}
