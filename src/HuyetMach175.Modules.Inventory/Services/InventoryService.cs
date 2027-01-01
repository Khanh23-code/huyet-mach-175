using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Inventory.DTOs.Common;
using HuyetMach175.Modules.Inventory.DTOs.Inventory;
using HuyetMach175.Modules.Inventory.Processing;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Inventory.Services;

public class InventoryService : IInventoryService
{
    private readonly ApplicationDbContext _context;

    public InventoryService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<InventorySummaryResponse> GetInventorySummaryAsync(InventorySummaryFilterDto filter)
    {
        var now = DateTime.UtcNow;
        var expiringThreshold = now.AddDays(3);

        var query = _context.BloodBags
            .AsNoTracking()
            .Include(b => b.ComponentType)
            .AsQueryable();

        if (filter.StorageLocationId.HasValue)
        {
            query = query.Where(b => b.LocationId == filter.StorageLocationId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.BloodType))
        {
            var parsedBloodType = ParseBloodTypeOrThrow(filter.BloodType);
            query = query.Where(b => b.BloodType == parsedBloodType);
        }

        if (!string.IsNullOrWhiteSpace(filter.RhFactor))
        {
            var parsedRh = ParseRhFactorOrThrow(filter.RhFactor);
            query = query.Where(b => b.RhFactor == parsedRh);
        }

        if (!string.IsNullOrWhiteSpace(filter.ComponentType))
        {
            var componentCode = ParseComponentCodeOrThrow(filter.ComponentType);
            query = query.Where(b => b.ComponentType != null && b.ComponentType.TypeCode == componentCode);
        }

        if (filter.IsExpiringSoon == true)
        {
            query = query.Where(b => b.ExpiredAt >= now && b.ExpiredAt <= expiringThreshold);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            var stStr = filter.Status.Trim().ToUpperInvariant();
            if (stStr is "EXPIRED")
            {
                query = query.Where(b =>
                    b.ExpiredAt < now &&
                    b.Status != BagStatus.DISCARDED &&
                    b.Status != BagStatus.TRANSFUSED &&
                    b.Status != BagStatus.ISSUED &&
                    b.Status != BagStatus.PROCESSED);
            }
            else if (stStr is "DISPOSAL_PENDING")
            {
                query = query.Where(b =>
                    b.Status == BagStatus.LOCKED ||
                    (b.ExpiredAt < now &&
                     b.Status != BagStatus.DISCARDED &&
                     b.Status != BagStatus.TRANSFUSED &&
                     b.Status != BagStatus.ISSUED &&
                     b.Status != BagStatus.PROCESSED));
            }
            else if (stStr is "DISCARDED")
            {
                query = query.Where(b => b.Status == BagStatus.DISCARDED);
            }
            else if (stStr is "TESTING")
            {
                query = query.Where(b => b.Status == BagStatus.READY_TESTING || b.Status == BagStatus.TESTED_PASSED);
            }
            else if (stStr is "PROCESSING")
            {
                query = query.Where(b => b.Status == BagStatus.PROCESSED);
            }
            else if (Enum.TryParse<BagStatus>(stStr, true, out var parsedStatus))
            {
                if (parsedStatus == BagStatus.AVAILABLE)
                {
                    query = query.Where(b => b.Status == BagStatus.AVAILABLE && b.ExpiredAt >= now);
                }
                else
                {
                    query = query.Where(b => b.Status == parsedStatus);
                }
            }
            else
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Trạng thái lọc tồn kho '{filter.Status}' không hợp lệ.");
            }
        }

        var groupedRows = await query
            .GroupBy(b => new
            {
                b.BloodType,
                b.RhFactor,
                ComponentCode = b.ComponentType != null ? b.ComponentType.TypeCode : ComponentCode.WB,
                ComponentTypeName = b.ComponentType != null ? b.ComponentType.TypeName : "Máu toàn phần",
                b.Status,
                IsExpired = b.ExpiredAt < now,
                IsExpiringSoon = b.ExpiredAt >= now && b.ExpiredAt <= expiringThreshold
            })
            .Select(g => new
            {
                g.Key.BloodType,
                g.Key.RhFactor,
                g.Key.ComponentCode,
                g.Key.ComponentTypeName,
                g.Key.Status,
                g.Key.IsExpired,
                g.Key.IsExpiringSoon,
                BagCount = g.Count(),
                TotalVolumeMl = g.Sum(x => x.VolumeMl)
            })
            .ToListAsync();

        var totalBags = groupedRows.Sum(r => r.BagCount);
        var totalVolumeMl = groupedRows.Sum(r => r.TotalVolumeMl);

        var availableBags = groupedRows
            .Where(r => r.Status == BagStatus.AVAILABLE && !r.IsExpired)
            .Sum(r => r.BagCount);

        var reservedBags = groupedRows
            .Where(r => r.Status == BagStatus.RESERVED && !r.IsExpired)
            .Sum(r => r.BagCount);

        var expiringSoonBags = groupedRows
            .Where(r =>
                (r.Status == BagStatus.AVAILABLE ||
                 r.Status == BagStatus.READY_TESTING ||
                 r.Status == BagStatus.TESTED_PASSED ||
                 r.Status == BagStatus.LOCKED ||
                 r.Status == BagStatus.RESERVED) &&
                r.IsExpiringSoon)
            .Sum(r => r.BagCount);

        var disposalPendingBags = groupedRows
            .Where(r =>
                r.Status == BagStatus.LOCKED ||
                (r.IsExpired &&
                 r.Status != BagStatus.DISCARDED &&
                 r.Status != BagStatus.TRANSFUSED &&
                 r.Status != BagStatus.ISSUED &&
                 r.Status != BagStatus.PROCESSED))
            .Sum(r => r.BagCount);

        var testingOrProcessingBags = groupedRows
            .Where(r =>
                r.Status == BagStatus.NEWLY_COLLECTED ||
                r.Status == BagStatus.READY_TESTING ||
                r.Status == BagStatus.TESTED_PASSED)
            .Sum(r => r.BagCount);

        var overview = new InventoryOverviewDto
        {
            TotalBags = totalBags,
            TotalVolumeMl = totalVolumeMl,
            AvailableBags = availableBags,
            ReservedBags = reservedBags,
            ExpiringSoonBags = expiringSoonBags,
            DisposalPendingBags = disposalPendingBags,
            TestingOrProcessingBags = testingOrProcessingBags
        };

        var breakdown = groupedRows
            .GroupBy(r => new
            {
                r.BloodType,
                r.RhFactor,
                r.ComponentCode,
                r.ComponentTypeName,
                Status = ResolveEffectiveStatusFromFlags(r.Status, r.IsExpired)
            })
            .Select(g => new InventoryBreakdownItemDto
            {
                BloodType = g.Key.BloodType.ToString(),
                RhFactor = g.Key.RhFactor.ToString(),
                BloodGroup = InventoryProcessing.FormatBloodGroup(g.Key.BloodType, g.Key.RhFactor),
                ComponentType = InventoryProcessing.FormatComponentCode(g.Key.ComponentCode),
                ComponentTypeName = g.Key.ComponentTypeName,
                Status = g.Key.Status,
                TotalBags = g.Sum(x => x.BagCount),
                TotalVolumeMl = g.Sum(x => x.TotalVolumeMl)
            })
            .OrderBy(i => i.BloodType)
            .ThenBy(i => i.RhFactor)
            .ThenBy(i => i.ComponentType)
            .ThenBy(i => i.Status)
            .ToList();

        return new InventorySummaryResponse
        {
            SummaryDate = now,
            Overview = overview,
            Breakdown = breakdown
        };
    }

    public async Task<PagedResult<ExpiringSoonBagDto>> GetExpiringSoonBagsAsync(ExpiringSoonFilterDto filter)
    {
        var daysThreshold = filter.DaysThreshold > 0 ? filter.DaysThreshold : 3;
        var now = DateTime.UtcNow;
        var thresholdDate = now.AddDays(daysThreshold);

        var query = _context.BloodBags
            .AsNoTracking()
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .Where(b => b.ExpiredAt >= now && b.ExpiredAt <= thresholdDate)
            .AsQueryable();

        if (filter.StorageLocationId.HasValue)
        {
            query = query.Where(b => b.LocationId == filter.StorageLocationId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.BloodType))
        {
            var parsedBloodType = ParseBloodTypeOrThrow(filter.BloodType);
            query = query.Where(b => b.BloodType == parsedBloodType);
        }

        if (!string.IsNullOrWhiteSpace(filter.RhFactor))
        {
            var parsedRh = ParseRhFactorOrThrow(filter.RhFactor);
            query = query.Where(b => b.RhFactor == parsedRh);
        }

        if (!string.IsNullOrWhiteSpace(filter.ComponentType))
        {
            var componentCode = ParseComponentCodeOrThrow(filter.ComponentType);
            query = query.Where(b => b.ComponentType != null && b.ComponentType.TypeCode == componentCode);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(b => EF.Functions.ILike(b.Barcode, $"%{kw}%"));
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            var stStr = filter.Status.Trim().ToUpperInvariant();
            if (!Enum.TryParse<BagStatus>(stStr, true, out var parsedStatus))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Trạng thái túi máu '{filter.Status}' không hợp lệ.");
            }
            query = query.Where(b => b.Status == parsedStatus);
        }
        else
        {
            query = query.Where(b =>
                b.Status == BagStatus.AVAILABLE ||
                b.Status == BagStatus.READY_TESTING ||
                b.Status == BagStatus.TESTED_PASSED ||
                b.Status == BagStatus.LOCKED ||
                b.Status == BagStatus.RESERVED);
        }

        var totalCount = await query.CountAsync();

        var pageNumber = filter.PageNumber > 0 ? filter.PageNumber : 1;
        var pageSize = filter.PageSize > 0 ? Math.Min(filter.PageSize, 100) : 20;

        var items = await query
            .OrderBy(b => b.ExpiredAt)
            .ThenBy(b => b.CollectedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(b => new
            {
                b.BagId,
                b.Barcode,
                b.BloodType,
                b.RhFactor,
                b.ComponentTypeId,
                ComponentTypeCode = b.ComponentType != null ? b.ComponentType.TypeCode.ToString() : string.Empty,
                ComponentTypeName = b.ComponentType != null ? b.ComponentType.TypeName : string.Empty,
                b.VolumeMl,
                b.Status,
                b.LocationId,
                StorageLocationName = b.Location != null ? b.Location.RefrigeratorName + " - " + b.Location.ShelfNumber : null,
                LocationZone = b.Location != null ? b.Location.Zone : (StorageZone?)null,
                b.CollectedAt,
                b.ExpiredAt
            })
            .ToListAsync();

        var dtos = items.Select(b =>
        {
            var diff = b.ExpiredAt - now;
            var daysRemaining = (int)Math.Max(0, Math.Ceiling(diff.TotalDays));
            var hoursRemaining = Math.Max(0, Math.Round(diff.TotalHours, 1));
            var bloodGroup = InventoryProcessing.FormatBloodGroup(b.BloodType, b.RhFactor);

            return new ExpiringSoonBagDto
            {
                BagId = b.BagId,
                Barcode = b.Barcode,
                BloodType = b.BloodType.ToString(),
                RhFactor = b.RhFactor.ToString(),
                BloodGroup = bloodGroup,
                ComponentTypeId = b.ComponentTypeId,
                ComponentTypeCode = b.ComponentTypeCode,
                ComponentTypeName = b.ComponentTypeName,
                VolumeMl = b.VolumeMl,
                Status = b.Status.ToString(),
                StorageLocationId = b.LocationId,
                StorageLocationName = b.StorageLocationName,
                LocationZone = b.LocationZone,
                RequiresZoneRelocation = b.LocationZone.HasValue && !BagRules.IsZoneCompatibleWithStatus(b.LocationZone.Value, b.Status),
                CollectedAt = b.CollectedAt,
                ExpiredAt = b.ExpiredAt,
                DaysRemaining = daysRemaining,
                HoursRemaining = hoursRemaining
            };
        }).ToList();

        return new PagedResult<ExpiringSoonBagDto>
        {
            Items = dtos,
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize
        };
    }

    public async Task<RelocateBloodBagResponse> RelocateBloodBagAsync(Guid bagId, RelocateBloodBagRequest request, Guid userId, string? ipAddress)
    {
        var bloodBag = await _context.BloodBags
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .FirstOrDefaultAsync(b => b.BagId == bagId);

        if (bloodBag == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy túi máu với mã #{bagId}.");
        }

        if (bloodBag.Status == BagStatus.DISCARDED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu '{bloodBag.Barcode}' đã bị tiêu hủy (DISCARDED), không thể điều chuyển.");
        }

        if (bloodBag.Status is BagStatus.TRANSFUSED or BagStatus.ISSUED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu '{bloodBag.Barcode}' đã xuất kho hoặc đã truyền ({bloodBag.Status}), không còn lưu trữ trong kho.");
        }

        if (bloodBag.Status == BagStatus.PROCESSED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu '{bloodBag.Barcode}' đã phân tách thành các chế phẩm con, không thể điều chuyển túi gốc.");
        }

        var newLocation = await _context.StorageLocations
            .FirstOrDefaultAsync(l => l.LocationId == request.NewStorageLocationId);

        if (newLocation == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ đích với mã #{request.NewStorageLocationId}.");
        }

        if (!newLocation.IsActive)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí lưu trữ '{newLocation.RefrigeratorName} - {newLocation.ShelfNumber}' đang bị vô hiệu hóa hoặc bảo trì.");
        }

        if (newLocation.IsFull)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí lưu trữ '{newLocation.RefrigeratorName} - {newLocation.ShelfNumber}' hiện đã đầy.");
        }

        if (newLocation.MaxCapacity.HasValue)
        {
            var activeStatuses = BloodComponentStorageRules.ActiveStorageStatuses;
            var currentCount = await _context.BloodBags.CountAsync(b =>
                b.LocationId == newLocation.LocationId && activeStatuses.Contains(b.Status));
            if (currentCount >= newLocation.MaxCapacity.Value)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Ngăn tủ '{newLocation.RefrigeratorName} - {newLocation.ShelfNumber}' đã đạt sức chứa tối đa ({currentCount}/{newLocation.MaxCapacity.Value} túi). Vui lòng chọn ngăn tủ khác.");
            }
        }

        if (bloodBag.LocationId == newLocation.LocationId)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu '{bloodBag.Barcode}' hiện đã ở tại vị trí '{newLocation.RefrigeratorName} - {newLocation.ShelfNumber}' rồi.");
        }

        var newLocName = $"{newLocation.RefrigeratorName} - {newLocation.ShelfNumber}";
        var now = DateTime.UtcNow;

        if (!BagRules.IsZoneCompatibleWithBag(newLocation.Zone, bloodBag, now))
        {
            var requiredZone = BagRules.GetRequiredZone(bloodBag.Status);
            var requiredZoneHint = requiredZone.HasValue
                ? BagRules.StorageZoneHint(requiredZone.Value)
                : "không xác định";

            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Vị trí '{newLocName}' thuộc phân khu '{BagRules.StorageZoneHint(newLocation.Zone)}' không tương thích với trạng thái túi máu hiện tại. Túi máu ở trạng thái này chỉ được phép điều chuyển vào phân khu {requiredZoneHint}.");
        }

        if (bloodBag.Status == BagStatus.LOCKED && newLocation.Zone == StorageZone.QUARANTINE)
        {
            var hasActiveDisposal = await _context.BloodDisposalItems
                .AsNoTracking()
                .AnyAsync(i => i.BagId == bloodBag.BagId && i.DisposalRecord != null &&
                               (i.DisposalRecord.Status == DisposalStatus.PENDING_APPROVAL ||
                                i.DisposalRecord.Status == DisposalStatus.APPROVED));
            if (hasActiveDisposal)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Túi máu '{bloodBag.Barcode}' đã nằm trong biên bản tiêu hủy, chỉ được chuyển sang phân khu Cách ly chờ hủy.");
            }
        }

        if (newLocation.Zone != StorageZone.DISPOSAL_HOLD &&
            !BagRules.IsStorageSuitable(bloodBag.ComponentType, newLocation.TargetTemperature))
        {
            var componentCode = bloodBag.ComponentType?.TypeName ?? "Máu toàn phần";
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Vị trí '{newLocName}' ({newLocation.TargetTemperature:0.#}°C) không phù hợp để bảo quản {componentCode} (cần {BagRules.StorageHint(bloodBag.ComponentType)}).");
        }

        var previousLocId = bloodBag.LocationId;
        var previousLocName = bloodBag.Location != null
            ? $"{bloodBag.Location.RefrigeratorName} - {bloodBag.Location.ShelfNumber}"
            : "Chưa phân bổ vị trí";

        await using var transaction = await _context.Database.BeginTransactionAsync();

        bloodBag.LocationId = newLocation.LocationId;

        var noteTrimmed = request.Note?.Trim();
        var changeReason = string.IsNullOrWhiteSpace(noteTrimmed)
            ? $"Điều chuyển vị trí túi máu {bloodBag.Barcode} từ '{previousLocName}' sang '{newLocName}'."
            : noteTrimmed;

        var auditLog = new AuditLog
        {
            TableName = "blood_bags",
            RecordId = bloodBag.BagId,
            ActionType = ActionType.UPDATE,
            OldState = JsonSerializer.Serialize(new
            {
                locationId = previousLocId,
                locationName = previousLocName
            }),
            NewState = JsonSerializer.Serialize(new
            {
                locationId = newLocation.LocationId,
                locationName = newLocName,
                note = noteTrimmed
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = changeReason,
            CreatedAt = now
        };

        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        var bloodGroup = InventoryProcessing.FormatBloodGroup(bloodBag.BloodType, bloodBag.RhFactor);
        var componentName = bloodBag.ComponentType?.TypeName ?? bloodBag.ComponentType?.TypeCode.ToString() ?? "Máu toàn phần";

        return new RelocateBloodBagResponse
        {
            BagId = bloodBag.BagId,
            Barcode = bloodBag.Barcode,
            BloodGroup = bloodGroup,
            ComponentTypeName = componentName,
            PreviousStorageLocationId = previousLocId,
            PreviousStorageLocationName = previousLocName,
            NewStorageLocationId = newLocation.LocationId,
            NewStorageLocationName = newLocName,
            Note = noteTrimmed,
            RelocatedAt = now,
            RelocatedBy = userId,
            Message = $"Điều chuyển túi máu {bloodBag.Barcode} sang vị trí '{newLocName}' thành công."
        };
    }

    private static BloodType ParseBloodTypeOrThrow(string rawBloodType)
    {
        var btStr = rawBloodType.Trim().ToUpperInvariant();
        if (!Enum.TryParse<BloodType>(btStr, true, out var parsed))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Nhóm máu ABO '{rawBloodType}' không hợp lệ.");
        }
        return parsed;
    }

    private static RhFactor ParseRhFactorOrThrow(string rawRh)
    {
        var rhStr = rawRh.Trim().ToUpperInvariant();
        return rhStr switch
        {
            "+" or "POS" or "POSITIVE" => RhFactor.POSITIVE,
            "-" or "NEG" or "NEGATIVE" => RhFactor.NEGATIVE,
            _ => throw new HttpException(StatusCodes.Status400BadRequest, $"Yếu tố Rh '{rawRh}' không hợp lệ.")
        };
    }

    private static ComponentCode ParseComponentCodeOrThrow(string rawComponent)
    {
        var componentCode = InventoryProcessing.MapComponentCode(rawComponent);
        if (!componentCode.HasValue)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Loại chế phẩm máu '{rawComponent}' không hợp lệ.");
        }
        return componentCode.Value;
    }

    private static string ResolveEffectiveStatusFromFlags(BagStatus status, bool isExpired)
    {
        if (status == BagStatus.DISCARDED)
        {
            return BagStatus.DISCARDED.ToString();
        }

        if (isExpired
            && status != BagStatus.TRANSFUSED
            && status != BagStatus.ISSUED
            && status != BagStatus.PROCESSED)
        {
            return "EXPIRED";
        }

        return status.ToString();
    }
}