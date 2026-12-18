using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Inventory.DTOs.Common;
using HuyetMach175.Modules.Inventory.DTOs.Processing;
using HuyetMach175.Modules.Inventory.Mappings;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using HuyetMach175.Modules.Inventory.Processing;

namespace HuyetMach175.Modules.Inventory.Services;

public class BloodProcessingService : IBloodProcessingService
{
    private readonly ApplicationDbContext _context;

    public BloodProcessingService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<ProcessingQueueItemDto>> GetProcessingQueueAsync(ProcessingQueueFilterDto filter)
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
            .Include(b => b.TestResults)
                .ThenInclude(t => t.Technician)
            .Where(b => b.Status == BagStatus.TESTED_PASSED &&
                        b.ComponentType != null &&
                        b.ComponentType.TypeCode == ComponentCode.WB &&
                        b.ParentBagId == null)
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
            var lab = b.ToLabSummary();

            return new ProcessingQueueItemDto
            {
                BagId = b.BagId,
                Barcode = b.Barcode,
                DonorCode = donor?.CitizenId,
                DonorName = donor?.FullName,
                ComponentTypeCode = b.ComponentType?.TypeCode.ToString() ?? string.Empty,
                ComponentTypeName = b.ComponentType?.TypeName ?? string.Empty,
                VolumeMl = b.VolumeMl,
                BloodType = b.BloodType.ToString(),
                RhFactor = b.RhFactor.ToString(),
                BloodGroup = BloodBagMappings.FormatBloodGroup(b.BloodType, b.RhFactor),
                StorageLocationId = b.LocationId,
                StorageLocationName = b.Location != null ? $"{b.Location.RefrigeratorName} - {b.Location.ShelfNumber}" : null,
                CollectedAt = b.CollectedAt,
                TestedAt = lab?.TestedAt,
                ExpiredAt = b.ExpiredAt,
                IsExpired = b.ExpiredAt <= now,
                Status = b.Status.ToString(),
                Source = b.ToSourceDto(),
                LabTest = lab
            };
        }).ToList();

        return new PagedResult<ProcessingQueueItemDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<List<ComponentTypeOptionDto>> GetSeparableComponentTypesAsync()
    {
        var types = await _context.BloodComponentTypes
            .AsNoTracking()
            .Where(ct => ct.TypeCode != ComponentCode.WB)
            .ToListAsync();

        return types
            .OrderBy(ct => ct.TypeCode)
            .Select(ct => new ComponentTypeOptionDto
            {
                ComponentTypeId = ct.ComponentTypeId,
                TypeCode = ct.TypeCode.ToString(),
                TypeName = ct.TypeName,
                LifeDays = ct.LifeDays,
                StorageTemperature = ct.StorageTemperature
            })
            .ToList();
    }

    public async Task<SeparateBloodBagResponse> SeparateBloodBagAsync(SeparateBloodBagRequest request, Guid userId, string? ipAddress)
    {
        var identifier = !string.IsNullOrWhiteSpace(request.ParentBarcode)
            ? request.ParentBarcode.Trim()
            : request.ParentBagId?.Trim();

        if (string.IsNullOrWhiteSpace(identifier))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã định danh túi máu mẹ (parentBarcode hoặc parentBagId) là bắt buộc.");
        }

        if (request.Components == null || request.Components.Count == 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Danh sách chế phẩm con cần phân tách không được để trống.");
        }

        var requested = new List<(ComponentSeparationItemDto Item, ComponentCode Code)>();
        foreach (var item in request.Components)
        {
            var code = MapComponentCode(item.ComponentType);
            if (code == null || code == ComponentCode.WB)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Loại chế phẩm '{item.ComponentType}' không hợp lệ. Các loại cho phép: RED_BLOOD_CELLS (PRBC), PLASMA (FFP), PLATELETS (PLT).");
            }

            if (requested.Any(r => r.Code == code.Value))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Loại chế phẩm '{code}' bị khai báo trùng. Mỗi loại chỉ được tạo một túi trong một lần điều chế.");
            }

            requested.Add((item, code.Value));
        }

        Guid? parsedBagId = Guid.TryParse(identifier, out var parsedId) ? parsedId : null;

        var parentBag = await _context.BloodBags
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .FirstOrDefaultAsync(b => b.Barcode == identifier || (parsedBagId.HasValue && b.BagId == parsedBagId.Value));

        if (parentBag == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy túi máu với mã '{identifier}'.");
        }

        if (parentBag.Status == BagStatus.PROCESSED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu '{parentBag.Barcode}' đã được điều chế trước đó.");
        }

        if (parentBag.Status != BagStatus.TESTED_PASSED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu đang ở trạng thái '{parentBag.Status}', không hợp lệ để điều chế. Chỉ túi máu đã xét nghiệm đạt chuẩn ('TESTED_PASSED') mới được đưa vào phân tách chế phẩm.");
        }

        if (parentBag.ComponentType?.TypeCode != ComponentCode.WB)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Chỉ túi máu toàn phần (WB) mới có thể thực hiện ép tách thành các chế phẩm con.");
        }

        var now = DateTime.UtcNow;

        if (parentBag.ExpiredAt <= now)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Túi máu '{parentBag.Barcode}' đã hết hạn sử dụng, không thể điều chế.");
        }

        var totalVolume = requested.Sum(r => r.Item.VolumeMl);
        if (totalVolume > parentBag.VolumeMl)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Tổng thể tích các chế phẩm ({totalVolume} ml) vượt quá thể tích túi mẹ ({parentBag.VolumeMl} ml).");
        }

        var componentTypes = await _context.BloodComponentTypes.ToListAsync();

        var requestedLocationIds = requested.Select(r => r.Item.StorageLocationId).Distinct().ToList();
        var locations = await _context.StorageLocations
            .Where(l => requestedLocationIds.Contains(l.LocationId))
            .ToDictionaryAsync(l => l.LocationId);

        var typeByCode = new Dictionary<ComponentCode, BloodComponentType>();

        foreach (var (item, code) in requested)
        {
            var compType = componentTypes.FirstOrDefault(ct => ct.TypeCode == code);
            if (compType == null)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Hệ thống chưa thiết lập loại chế phẩm máu cho mã '{code}'.");
            }

            typeByCode[code] = compType;

            if (parentBag.CollectedAt.AddDays(compType.LifeDays) <= now)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Chế phẩm {code} sẽ quá hạn ngay khi tạo (hạn dùng tính từ ngày thu gom {compType.LifeDays} ngày).");
            }

            if (!locations.TryGetValue(item.StorageLocationId, out var loc))
            {
                throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ với ID {item.StorageLocationId}.");
            }

            var locName = $"{loc.RefrigeratorName} - {loc.ShelfNumber}";

            if (!loc.IsActive)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí lưu trữ '{locName}' đang bị vô hiệu hóa hoặc bảo trì.");
            }

            if (loc.IsFull)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí lưu trữ '{locName}' hiện đã đầy.");
            }

            if (!BagRules.IsZoneCompatibleWithStatus(loc.Zone, BagStatus.AVAILABLE))
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Vị trí '{locName}' thuộc phân khu '{BagRules.StorageZoneHint(loc.Zone)}' ({loc.Zone}). Chế phẩm {code} sau điều chế ở trạng thái AVAILABLE bắt buộc phải lưu trữ tại tủ phân khu Sẵn sàng cấp phát (RELEASED).");
            }

            if (!BagRules.IsStorageSuitable(compType, loc.TargetTemperature))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí '{locName}' ({loc.TargetTemperature:0.#}°C) không phù hợp để bảo quản {code} (cần {BagRules.StorageHint(compType)}).");
            }
        }

        var activeStatuses = BloodComponentStorageRules.ActiveStorageStatuses;
        var currentCountsByLocation = await _context.BloodBags
            .Where(b => b.LocationId.HasValue &&
                        requestedLocationIds.Contains(b.LocationId.Value) &&
                        activeStatuses.Contains(b.Status))
            .GroupBy(b => b.LocationId!.Value)
            .Select(g => new { LocationId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.LocationId, x => x.Count);
        var incomingCountsByLocation = requested
            .GroupBy(r => r.Item.StorageLocationId)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var (locId, incomingCount) in incomingCountsByLocation)
        {
            if (locations.TryGetValue(locId, out var loc) && loc.MaxCapacity.HasValue)
            {
                var currentCount = currentCountsByLocation.GetValueOrDefault(locId, 0);
                if (currentCount + incomingCount > loc.MaxCapacity.Value)
                {
                    throw new HttpException(StatusCodes.Status400BadRequest,
                        $"Ngăn tủ '{loc.RefrigeratorName} - {loc.ShelfNumber}' không đủ sức chứa cho {incomingCount} túi chế phẩm mới ({currentCount}/{loc.MaxCapacity.Value} túi). Vui lòng chọn ngăn tủ khác.");
                }
            }
        }

        var childBarcodes = requested.Select(r => BagRules.ChildBarcode(parentBag.Barcode, r.Code)).ToList();
        var clash = await _context.BloodBags
            .Where(b => childBarcodes.Contains(b.Barcode))
            .Select(b => b.Barcode)
            .FirstOrDefaultAsync();

        if (clash != null)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Mã túi chế phẩm '{clash}' đã tồn tại trong hệ thống.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var childBags = new List<BloodBag>();
        var derivedDtos = new List<DerivedComponentDto>();

        foreach (var (item, code) in requested)
        {
            var compType = typeByCode[code];
            var loc = locations[item.StorageLocationId];
            var childBarcode = BagRules.ChildBarcode(parentBag.Barcode, code);
            var expiredAt = parentBag.CollectedAt.AddDays(compType.LifeDays);

            var childBag = new BloodBag
            {
                Barcode = childBarcode,
                ParentBagId = parentBag.BagId,
                SessionId = parentBag.SessionId,
                ComponentTypeId = compType.ComponentTypeId,
                LocationId = loc.LocationId,
                BloodType = parentBag.BloodType,
                RhFactor = parentBag.RhFactor,
                VolumeMl = item.VolumeMl,
                CollectedAt = parentBag.CollectedAt,
                ExpiredAt = expiredAt,
                Status = BagStatus.AVAILABLE,
                CreatedAt = now
            };

            _context.BloodBags.Add(childBag);
            childBags.Add(childBag);

            derivedDtos.Add(new DerivedComponentDto
            {
                Barcode = childBarcode,
                ComponentTypeCode = compType.TypeCode.ToString(),
                ComponentTypeName = compType.TypeName,
                BloodType = childBag.BloodType.ToString(),
                RhFactor = childBag.RhFactor.ToString(),
                BloodGroup = InventoryProcessing.FormatBloodGroup(childBag.BloodType, childBag.RhFactor),
                VolumeMl = childBag.VolumeMl,
                Status = childBag.Status.ToString(),
                StorageLocationId = loc.LocationId,
                StorageLocationName = $"{loc.RefrigeratorName} - {loc.ShelfNumber}",
                CollectedAt = childBag.CollectedAt,
                ExpiredAt = expiredAt
            });
        }

        var oldParentBagStatus = parentBag.Status;
        var oldParentStatus = oldParentBagStatus.ToString();
        parentBag.Status = BagStatus.PROCESSED;
        parentBag.LocationId = null;

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Túi máu '{parentBag.Barcode}' vừa được điều chế bởi người khác. Vui lòng tải lại hàng chờ.");
        }

        for (int i = 0; i < childBags.Count; i++)
        {
            derivedDtos[i].BagId = childBags[i].BagId;
        }

        var parentChangeReason = AuditLogHelper.TruncateSafe(
            $"Hoàn tất điều chế. Túi máu toàn phần {parentBag.Barcode} đã được ép tách thành {childBags.Count} chế phẩm con: {string.Join(", ", childBags.Select(cb => cb.Barcode))}.");

        var parentAuditLog = new AuditLog
        {
            TableName = "blood_bags",
            RecordId = parentBag.BagId,
            ActionType = ActionType.STATUS_CHANGE,
            OldState = JsonSerializer.Serialize(new
            {
                status = oldParentStatus,
                barcode = parentBag.Barcode
            }),
            NewState = JsonSerializer.Serialize(new
            {
                status = BagStatus.PROCESSED.ToString(),
                derivedBagCount = childBags.Count,
                derivedBarcodes = childBags.Select(cb => cb.Barcode).ToList()
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = parentChangeReason,
            CreatedAt = now
        };

        _context.AuditLogs.Add(parentAuditLog);
        _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
            parentBag.BagId,
            oldParentBagStatus,
            BagStatus.PROCESSED,
            userId,
            parentAuditLog.LogId,
            parentChangeReason,
            now));

        for (int i = 0; i < childBags.Count; i++)
        {
            var child = childBags[i];
            var derived = derivedDtos[i];
            var childReason = AuditLogHelper.TruncateSafe(
                $"Tạo chế phẩm {derived.ComponentTypeCode} ({child.VolumeMl}ml) tách từ túi mẹ {parentBag.Barcode}, nhập kho tại {derived.StorageLocationName}.");

            var childAuditLog = AuditLogHelper.CreateAuditLog(
                "blood_bags",
                child.BagId,
                ActionType.INSERT,
                null,
                new
                {
                    barcode = child.Barcode,
                    parentBagId = parentBag.BagId,
                    parentBarcode = parentBag.Barcode,
                    componentTypeCode = derived.ComponentTypeCode,
                    bloodGroup = derived.BloodGroup,
                    volumeMl = child.VolumeMl,
                    status = child.Status.ToString(),
                    locationId = child.LocationId,
                    expiredAt = child.ExpiredAt
                },
                userId,
                childReason,
                ipAddress,
                now);

            _context.AuditLogs.Add(childAuditLog);
            _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
                child.BagId,
                BagStatus.AVAILABLE,
                BagStatus.AVAILABLE,
                userId,
                childAuditLog.LogId,
                childReason,
                now));
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        var technician = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId);
        var technicianName = technician?.FullName ?? $"KTV #{userId}";

        return new SeparateBloodBagResponse
        {
            ParentBagId = parentBag.BagId,
            ParentBarcode = parentBag.Barcode,
            ParentStatus = parentBag.Status.ToString(),
            ProcessedAt = now,
            TechnicianId = userId,
            TechnicianName = technicianName,
            DerivedComponents = derivedDtos,
            Message = $"Điều chế túi máu {parentBag.Barcode} thành công. Đã sinh {childBags.Count} túi chế phẩm con sẵn sàng lưu kho và cấp phát."
        };
    }

    private static ComponentCode? MapComponentCode(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;

        var clean = input.Trim().ToUpperInvariant();
        return clean switch
        {
            "RED_BLOOD_CELLS" or "PRBC" or "RBC" or "KHỐI HỒNG CẦU" or "HỒNG CẦU" => ComponentCode.PRBC,
            "PLASMA" or "FFP" or "HUYẾT TƯƠNG" or "HUYẾT TƯƠNG TƯƠI ĐÔNG LẠNH" => ComponentCode.FFP,
            "PLATELETS" or "PLT" or "TIỂU CẦU" or "KHỐI TIỂU CẦU" => ComponentCode.PLT,
            _ => Enum.TryParse<ComponentCode>(clean, true, out var parsed) ? parsed : null
        };
    }
}