using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Inventory.DTOs.Common;
using HuyetMach175.Modules.Inventory.DTOs.StorageLocations;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Inventory.Services;

public class StorageLocationsService : IStorageLocationsService
{
    private readonly ApplicationDbContext _context;

    public StorageLocationsService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<StorageLocationDto>> GetStorageLocationsAsync(StorageLocationFilterDto filter)
    {
        var query = _context.StorageLocations.AsNoTracking();

        var activeStatuses = BloodComponentStorageRules.ActiveStorageStatuses;

        if (filter.AvailableOnly == true)
        {
            query = query.Where(l =>
                l.IsActive &&
                !l.IsFull &&
                (!l.MaxCapacity.HasValue || l.BloodBags.Count(b => activeStatuses.Contains(b.Status)) < l.MaxCapacity.Value));
        }
        else
        {
            if (filter.IsActive.HasValue)
            {
                query = query.Where(l => l.IsActive == filter.IsActive.Value);
            }

            if (filter.IsFull.HasValue)
            {
                query = query.Where(l => l.IsFull == filter.IsFull.Value);
            }
        }

        if (filter.Zone.HasValue)
        {
            query = query.Where(l => l.Zone == filter.Zone.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim().ToLower();
            query = query.Where(l =>
                l.RefrigeratorName.ToLower().Contains(search) ||
                l.ShelfNumber.ToLower().Contains(search));
        }

        var totalCount = await query.CountAsync();

        var pageNumber = filter.PageNumber > 0 ? filter.PageNumber : 1;
        var pageSize = filter.PageSize > 0 ? Math.Min(filter.PageSize, 100) : 20;

        var now = DateTime.UtcNow;
        var expiringThreshold = now.AddDays(3);

        var items = await query
            .OrderBy(l => l.RefrigeratorName)
            .ThenBy(l => l.ShelfNumber)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new StorageLocationDto
            {
                LocationId = l.LocationId,
                RefrigeratorName = l.RefrigeratorName,
                ShelfNumber = l.ShelfNumber,
                TargetTemperature = l.TargetTemperature,
                Zone = l.Zone,
                MaxCapacity = l.MaxCapacity,
                IsFull = l.IsFull,
                IsActive = l.IsActive,
                CurrentBagsCount = l.BloodBags.Count(b => activeStatuses.Contains(b.Status)),
                ExpiringSoonBagsCount = l.BloodBags.Count(b =>
                    activeStatuses.Contains(b.Status) &&
                    b.ExpiredAt >= now &&
                    b.ExpiredAt <= expiringThreshold)
            })
            .ToListAsync();

        return new PagedResult<StorageLocationDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize
        };
    }

    public async Task<StorageLocationDto> GetStorageLocationByIdAsync(Guid id)
    {
        var now = DateTime.UtcNow;
        var expiringThreshold = now.AddDays(3);
        var activeStatuses = BloodComponentStorageRules.ActiveStorageStatuses;

        var location = await _context.StorageLocations
            .AsNoTracking()
            .Where(l => l.LocationId == id)
            .Select(l => new StorageLocationDto
            {
                LocationId = l.LocationId,
                RefrigeratorName = l.RefrigeratorName,
                ShelfNumber = l.ShelfNumber,
                TargetTemperature = l.TargetTemperature,
                Zone = l.Zone,
                MaxCapacity = l.MaxCapacity,
                IsFull = l.IsFull,
                IsActive = l.IsActive,
                CurrentBagsCount = l.BloodBags.Count(b => activeStatuses.Contains(b.Status)),
                ExpiringSoonBagsCount = l.BloodBags.Count(b =>
                    activeStatuses.Contains(b.Status) &&
                    b.ExpiredAt >= now &&
                    b.ExpiredAt <= expiringThreshold)
            })
            .FirstOrDefaultAsync();

        if (location == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ với mã #{id}.");
        }

        return location;
    }

    public async Task<StorageLocationDto> CreateStorageLocationAsync(CreateStorageLocationRequest request, Guid userId, string? ipAddress)
    {
        var trimmedRefName = request.RefrigeratorName.Trim();
        var trimmedShelf = request.ShelfNumber.Trim();

        var isDuplicate = await _context.StorageLocations.AnyAsync(l =>
            l.RefrigeratorName.ToLower() == trimmedRefName.ToLower() &&
            l.ShelfNumber.ToLower() == trimmedShelf.ToLower());

        if (isDuplicate)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí ngăn '{trimmedShelf}' thuộc tủ '{trimmedRefName}' đã tồn tại trong hệ thống.");
        }

        var location = new StorageLocation
        {
            RefrigeratorName = trimmedRefName,
            ShelfNumber = trimmedShelf,
            TargetTemperature = request.TargetTemperature,
            Zone = request.Zone,
            MaxCapacity = request.MaxCapacity,
            IsFull = request.IsFull,
            IsActive = request.IsActive
        };

        _context.StorageLocations.Add(location);
        await _context.SaveChangesAsync();

        var auditLog = new AuditLog
        {
            TableName = "storage_locations",
            RecordId = location.LocationId,
            ActionType = ActionType.INSERT,
            NewState = JsonSerializer.Serialize(new
            {
                location.LocationId,
                location.RefrigeratorName,
                location.ShelfNumber,
                location.TargetTemperature,
                Zone = location.Zone.ToString(),
                location.MaxCapacity,
                location.IsFull,
                location.IsActive
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            CreatedAt = DateTime.UtcNow
        };
        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        return new StorageLocationDto
        {
            LocationId = location.LocationId,
            RefrigeratorName = location.RefrigeratorName,
            ShelfNumber = location.ShelfNumber,
            TargetTemperature = location.TargetTemperature,
            Zone = location.Zone,
            MaxCapacity = location.MaxCapacity,
            IsFull = location.IsFull,
            IsActive = location.IsActive,
            CurrentBagsCount = 0,
            ExpiringSoonBagsCount = 0
        };
    }

    public async Task<StorageLocationDto> UpdateStorageLocationAsync(Guid id, UpdateStorageLocationRequest request, Guid userId, string? ipAddress)
    {
        var location = await _context.StorageLocations.FirstOrDefaultAsync(l => l.LocationId == id);
        if (location == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ với mã #{id}.");
        }

        var trimmedRefName = request.RefrigeratorName.Trim();
        var trimmedShelf = request.ShelfNumber.Trim();

        var isDuplicate = await _context.StorageLocations.AnyAsync(l =>
            l.LocationId != id &&
            l.RefrigeratorName.ToLower() == trimmedRefName.ToLower() &&
            l.ShelfNumber.ToLower() == trimmedShelf.ToLower());

        if (isDuplicate)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí ngăn '{trimmedShelf}' thuộc tủ '{trimmedRefName}' đã được sử dụng bởi vị trí khác.");
        }

        var activeStatuses = BloodComponentStorageRules.ActiveStorageStatuses;
        var activeBagsCount = await _context.BloodBags.CountAsync(b =>
            b.LocationId == id && activeStatuses.Contains(b.Status));

        if (location.Zone != request.Zone && activeBagsCount > 0)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Không thể đổi phân khu lưu trữ từ '{BloodComponentStorageRules.StorageZoneHint(location.Zone)}' ({location.Zone}) sang '{BloodComponentStorageRules.StorageZoneHint(request.Zone)}' ({request.Zone}) vì ngăn tủ đang chứa {activeBagsCount} túi máu. Vui lòng điều chuyển hết túi máu ra trước khi đổi mục đích sử dụng tủ.");
        }

        if (location.TargetTemperature != request.TargetTemperature && activeBagsCount > 0 && request.Zone != StorageZone.DISPOSAL_HOLD)
        {
            var activeComponentTypes = await _context.BloodBags
                .AsNoTracking()
                .Where(b => b.LocationId == id && activeStatuses.Contains(b.Status))
                .Select(b => b.ComponentType)
                .Where(ct => ct != null)
                .Distinct()
                .ToListAsync();

            var incompatibleComponents = activeComponentTypes
                .Where(ct => !BloodComponentStorageRules.IsStorageSuitable(ct, request.TargetTemperature))
                .Select(ct => $"{ct!.TypeName} ({ct.TypeCode}: cần {BloodComponentStorageRules.StorageHint(ct)})")
                .ToList();

            if (incompatibleComponents.Count > 0)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Không thể đổi nhiệt độ mục tiêu sang {request.TargetTemperature:0.#}°C vì ngăn tủ đang chứa {activeBagsCount} túi máu thuộc chế phẩm không tương thích: {string.Join("; ", incompatibleComponents)}. Vui lòng điều chuyển túi máu ra trước.");
            }
        }

        if (request.MaxCapacity.HasValue && activeBagsCount > request.MaxCapacity.Value)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Không thể đặt sức chứa tối đa ({request.MaxCapacity.Value} túi) nhỏ hơn số túi máu đang lưu trữ trong ngăn ({activeBagsCount} túi).");
        }

        var oldState = JsonSerializer.Serialize(new
        {
            location.LocationId,
            location.RefrigeratorName,
            location.ShelfNumber,
            location.TargetTemperature,
            Zone = location.Zone.ToString(),
            location.MaxCapacity,
            location.IsFull,
            location.IsActive
        });

        location.RefrigeratorName = trimmedRefName;
        location.ShelfNumber = trimmedShelf;
        location.TargetTemperature = request.TargetTemperature;
        location.Zone = request.Zone;
        location.MaxCapacity = request.MaxCapacity;
        location.IsFull = request.IsFull;
        location.IsActive = request.IsActive;

        var auditLog = new AuditLog
        {
            TableName = "storage_locations",
            RecordId = location.LocationId,
            ActionType = ActionType.UPDATE,
            OldState = oldState,
            NewState = JsonSerializer.Serialize(new
            {
                location.LocationId,
                location.RefrigeratorName,
                location.ShelfNumber,
                location.TargetTemperature,
                Zone = location.Zone.ToString(),
                location.MaxCapacity,
                location.IsFull,
                location.IsActive
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            CreatedAt = DateTime.UtcNow
        };
        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        var now = DateTime.UtcNow;
        var expiringThreshold = now.AddDays(3);

        var currentBags = activeBagsCount;

        var expiringSoonBags = await _context.BloodBags.CountAsync(b =>
            b.LocationId == id &&
            activeStatuses.Contains(b.Status) &&
            b.ExpiredAt >= now &&
            b.ExpiredAt <= expiringThreshold);

        return new StorageLocationDto
        {
            LocationId = location.LocationId,
            RefrigeratorName = location.RefrigeratorName,
            ShelfNumber = location.ShelfNumber,
            TargetTemperature = location.TargetTemperature,
            Zone = location.Zone,
            MaxCapacity = location.MaxCapacity,
            IsFull = location.IsFull,
            IsActive = location.IsActive,
            CurrentBagsCount = currentBags,
            ExpiringSoonBagsCount = expiringSoonBags
        };
    }

    public async Task DeleteStorageLocationAsync(Guid id, Guid userId, string? ipAddress)
    {
        var location = await _context.StorageLocations.FirstOrDefaultAsync(l => l.LocationId == id);
        if (location == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ với mã #{id}.");
        }

        var activeStatuses = BloodComponentStorageRules.ActiveStorageStatuses;
        var activeBagsCount = await _context.BloodBags.CountAsync(b =>
            b.LocationId == id && activeStatuses.Contains(b.Status));

        if (activeBagsCount > 0)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Không thể xóa vị trí lưu trữ đang có {activeBagsCount} túi máu đang bảo quản. Vui lòng điều chuyển các túi máu sang vị trí khác trước khi xóa.");
        }

        var oldState = JsonSerializer.Serialize(new
        {
            location.LocationId,
            location.RefrigeratorName,
            location.ShelfNumber,
            location.TargetTemperature,
            Zone = location.Zone.ToString(),
            location.IsFull,
            location.IsActive
        });

        var hasAnyReference = await _context.BloodBags.AnyAsync(b => b.LocationId == id);
        if (hasAnyReference)
        {
            location.IsActive = false;
        }
        else
        {
            _context.StorageLocations.Remove(location);
        }

        var deleteReason = AuditLogHelper.TruncateSafe(
            hasAnyReference
                ? $"Ngừng kích hoạt vị trí lưu trữ '{location.RefrigeratorName} - {location.ShelfNumber}' (Zone: {location.Zone}) do còn dữ liệu lịch sử túi máu tham chiếu."
                : $"Xóa vĩnh viễn vị trí lưu trữ '{location.RefrigeratorName} - {location.ShelfNumber}' (Zone: {location.Zone}).");

        var auditLog = new AuditLog
        {
            TableName = "storage_locations",
            RecordId = id,
            ActionType = ActionType.DELETE,
            OldState = oldState,
            NewState = hasAnyReference ? "{\"status\":\"deactivated\"}" : "{\"status\":\"physically_deleted\"}",
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = deleteReason,
            CreatedAt = DateTime.UtcNow
        };
        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();
    }
}
