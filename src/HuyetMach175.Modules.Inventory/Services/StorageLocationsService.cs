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

        if (filter.AvailableOnly == true)
        {
            query = query.Where(l => l.IsActive && !l.IsFull);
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
                IsFull = l.IsFull,
                IsActive = l.IsActive,
                CurrentBagsCount = l.BloodBags.Count(b =>
                    b.Status == BagStatus.AVAILABLE ||
                    b.Status == BagStatus.READY_TESTING ||
                    b.Status == BagStatus.TESTED_PASSED ||
                    b.Status == BagStatus.LOCKED ||
                    b.Status == BagStatus.RESERVED),
                ExpiringSoonBagsCount = l.BloodBags.Count(b =>
                    (b.Status == BagStatus.AVAILABLE ||
                     b.Status == BagStatus.READY_TESTING ||
                     b.Status == BagStatus.TESTED_PASSED ||
                     b.Status == BagStatus.LOCKED ||
                     b.Status == BagStatus.RESERVED) &&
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
                IsFull = l.IsFull,
                IsActive = l.IsActive,
                CurrentBagsCount = l.BloodBags.Count(b =>
                    b.Status == BagStatus.AVAILABLE ||
                    b.Status == BagStatus.READY_TESTING ||
                    b.Status == BagStatus.TESTED_PASSED ||
                    b.Status == BagStatus.LOCKED ||
                    b.Status == BagStatus.RESERVED),
                ExpiringSoonBagsCount = l.BloodBags.Count(b =>
                    (b.Status == BagStatus.AVAILABLE ||
                     b.Status == BagStatus.READY_TESTING ||
                     b.Status == BagStatus.TESTED_PASSED ||
                     b.Status == BagStatus.LOCKED ||
                     b.Status == BagStatus.RESERVED) &&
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

        if (location.Zone != request.Zone)
        {
            var activeBagsCount = await _context.BloodBags.CountAsync(b =>
                b.LocationId == id &&
                (b.Status == BagStatus.NEWLY_COLLECTED ||
                 b.Status == BagStatus.READY_TESTING ||
                 b.Status == BagStatus.TESTED_PASSED ||
                 b.Status == BagStatus.AVAILABLE ||
                 b.Status == BagStatus.RESERVED ||
                 b.Status == BagStatus.LOCKED));

            if (activeBagsCount > 0)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Không thể đổi phân khu lưu trữ từ '{BloodComponentStorageRules.StorageZoneHint(location.Zone)}' ({location.Zone}) sang '{BloodComponentStorageRules.StorageZoneHint(request.Zone)}' ({request.Zone}) vì ngăn tủ đang chứa {activeBagsCount} túi máu. Vui lòng điều chuyển hết túi máu ra trước khi đổi mục đích sử dụng tủ.");
            }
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

        location.RefrigeratorName = trimmedRefName;
        location.ShelfNumber = trimmedShelf;
        location.TargetTemperature = request.TargetTemperature;
        location.Zone = request.Zone;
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

        var currentBags = await _context.BloodBags.CountAsync(b =>
            b.LocationId == id &&
            (b.Status == BagStatus.AVAILABLE ||
             b.Status == BagStatus.READY_TESTING ||
             b.Status == BagStatus.TESTED_PASSED ||
             b.Status == BagStatus.LOCKED ||
             b.Status == BagStatus.RESERVED));

        var expiringSoonBags = await _context.BloodBags.CountAsync(b =>
            b.LocationId == id &&
            (b.Status == BagStatus.AVAILABLE ||
             b.Status == BagStatus.READY_TESTING ||
             b.Status == BagStatus.TESTED_PASSED ||
             b.Status == BagStatus.LOCKED ||
             b.Status == BagStatus.RESERVED) &&
            b.ExpiredAt >= now &&
            b.ExpiredAt <= expiringThreshold);

        return new StorageLocationDto
        {
            LocationId = location.LocationId,
            RefrigeratorName = location.RefrigeratorName,
            ShelfNumber = location.ShelfNumber,
            TargetTemperature = location.TargetTemperature,
            Zone = location.Zone,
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

        var activeBagsCount = await _context.BloodBags.CountAsync(b =>
            b.LocationId == id &&
            (b.Status == BagStatus.AVAILABLE ||
             b.Status == BagStatus.READY_TESTING ||
             b.Status == BagStatus.TESTED_PASSED ||
             b.Status == BagStatus.LOCKED ||
             b.Status == BagStatus.RESERVED));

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
