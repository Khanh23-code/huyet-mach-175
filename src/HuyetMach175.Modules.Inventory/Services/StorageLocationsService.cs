using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Inventory.DTOs.Common;
using HuyetMach175.Modules.Inventory.DTOs.StorageLocations;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using HuyetMach175.SharedKernel.Notifications;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HuyetMach175.Modules.Inventory.Services;

public class StorageLocationsService : IStorageLocationsService
{
    private static readonly BagStatus[] QuarantinableStatuses =
    {
        BagStatus.NEWLY_COLLECTED,
        BagStatus.READY_TESTING,
        BagStatus.TESTED_PASSED,
        BagStatus.AVAILABLE,
        BagStatus.RESERVED
    };

    private readonly ApplicationDbContext _context;
    private readonly INotificationIngestionService? _notificationService;
    private readonly ILogger<StorageLocationsService>? _logger;

    public StorageLocationsService(
        ApplicationDbContext context,
        INotificationIngestionService? notificationService = null,
        ILogger<StorageLocationsService>? logger = null)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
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
                    b.ExpiredAt <= expiringThreshold),
                LatestRecordedTemperature = _context.StorageTemperatureLogs
                    .Where(tl => tl.LocationId == l.LocationId)
                    .OrderByDescending(tl => tl.RecordedAt)
                    .Select(tl => (decimal?)tl.RecordedTemperature)
                    .FirstOrDefault(),
                LatestRecordedAt = _context.StorageTemperatureLogs
                    .Where(tl => tl.LocationId == l.LocationId)
                    .OrderByDescending(tl => tl.RecordedAt)
                    .Select(tl => (DateTime?)tl.RecordedAt)
                    .FirstOrDefault(),
                LatestTempOutOfRange = _context.StorageTemperatureLogs
                    .Where(tl => tl.LocationId == l.LocationId)
                    .OrderByDescending(tl => tl.RecordedAt)
                    .Select(tl => tl.IsOutOfRange)
                    .FirstOrDefault(),
                HasOpenExcursion = _context.ColdChainExcursionIncidents
                    .Any(ci => ci.LocationId == l.LocationId && ci.Status == ColdChainIncidentStatus.OPEN)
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

    public async Task<List<StorageTemperatureLogDto>> GetTemperatureLogsAsync(Guid locationId, int limit = 50)
    {
        var location = await _context.StorageLocations
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.LocationId == locationId);

        if (location == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ #{locationId}.");
        }

        var clamped = Math.Clamp(limit <= 0 ? 50 : limit, 1, 200);
        var (_, _, rangeLabel) = ResolveAllowedRange(location.TargetTemperature);
        var locName = $"{location.RefrigeratorName} - {location.ShelfNumber}";

        var logs = await _context.StorageTemperatureLogs
            .AsNoTracking()
            .Include(l => l.RecordedByUser)
            .Where(l => l.LocationId == locationId)
            .OrderByDescending(l => l.RecordedAt)
            .Take(clamped)
            .ToListAsync();

        return logs.Select(l => new StorageTemperatureLogDto
        {
            LogId = l.LogId,
            LocationId = l.LocationId,
            LocationName = locName,
            TargetTemperature = location.TargetTemperature,
            RecordedTemperature = l.RecordedTemperature,
            IsOutOfRange = l.IsOutOfRange,
            AllowedRangeLabel = rangeLabel,
            RecordedBy = l.RecordedBy,
            RecordedByName = l.RecordedByUser?.FullName ?? $"NV #{l.RecordedBy}",
            RecordedAt = l.RecordedAt,
            Notes = l.Notes
        }).ToList();
    }

    public async Task<StorageTemperatureLogDto> RecordTemperatureLogAsync(
        Guid locationId,
        RecordStorageTemperatureRequest request,
        Guid userId,
        string? ipAddress)
    {
        var location = await _context.StorageLocations
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.LocationId == locationId);

        if (location == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ #{locationId}.");
        }

        var now = DateTime.UtcNow;
        var recordedAt = request.RecordedAt.HasValue
            ? (request.RecordedAt.Value.Kind == DateTimeKind.Utc
                ? request.RecordedAt.Value
                : request.RecordedAt.Value.ToUniversalTime())
            : now;

        if (recordedAt > now.AddMinutes(5))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Thời điểm ghi nhận nhiệt độ không được ở tương lai.");
        }

        var (minAllowed, maxAllowed, rangeLabel) = ResolveAllowedRange(location.TargetTemperature);
        var isOutOfRange = request.RecordedTemperature < minAllowed || request.RecordedTemperature > maxAllowed;
        var locName = $"{location.RefrigeratorName} - {location.ShelfNumber}";
        var trimmedNotes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

        var entry = new StorageTemperatureLog
        {
            LocationId = locationId,
            RecordedTemperature = request.RecordedTemperature,
            IsOutOfRange = isOutOfRange,
            RecordedBy = userId,
            RecordedAt = recordedAt,
            Notes = trimmedNotes
        };

        _context.StorageTemperatureLogs.Add(entry);
        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "storage_temperature_logs",
            entry.LogId,
            ActionType.INSERT,
            new { },
            new
            {
                locationId,
                locationName = locName,
                recordedTemperature = request.RecordedTemperature,
                targetTemperature = location.TargetTemperature,
                isOutOfRange
            },
            userId,
            $"Ghi nhận nhiệt độ tủ '{locName}': {request.RecordedTemperature:0.#}°C ({(isOutOfRange ? $"VƯỢT NGƯỠNG {rangeLabel}" : $"Đạt chuẩn {rangeLabel}")}).",
            ipAddress,
            now));

        await _context.SaveChangesAsync();

        var userName = await _context.Users
            .AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync();

        return new StorageTemperatureLogDto
        {
            LogId = entry.LogId,
            LocationId = locationId,
            LocationName = locName,
            TargetTemperature = location.TargetTemperature,
            RecordedTemperature = entry.RecordedTemperature,
            IsOutOfRange = entry.IsOutOfRange,
            AllowedRangeLabel = rangeLabel,
            RecordedBy = userId,
            RecordedByName = userName ?? $"NV #{userId}",
            RecordedAt = entry.RecordedAt,
            Notes = entry.Notes
        };
    }

    public async Task<ColdChainExcursionIncidentDto> QuarantineExcursionAsync(
        Guid locationId,
        QuarantineExcursionRequest request,
        Guid userId,
        string? ipAddress)
    {
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mô tả nguyên nhân sự cố chuỗi lạnh là bắt buộc.");
        }

        var now = DateTime.UtcNow;
        var startedAt = request.StartedAt.Kind == DateTimeKind.Utc
            ? request.StartedAt
            : request.StartedAt.ToUniversalTime();

        if (startedAt > now.AddMinutes(5))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Thời điểm bắt đầu sự cố không được ở tương lai.");
        }

        var result = await PostgresExceptionHelper.ExecuteWithUniqueRetryAsync(
            _context,
            async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                var location = await _context.StorageLocations
                    .FirstOrDefaultAsync(l => l.LocationId == locationId);

                if (location == null)
                {
                    throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ #{locationId}.");
                }

                var locName = $"{location.RefrigeratorName} - {location.ShelfNumber}";
                var incidentCode = await GenerateIncidentCodeAsync(now);

                var bagsToQuarantine = await _context.BloodBags
                    .Where(b => b.LocationId == locationId && QuarantinableStatuses.Contains(b.Status))
                    .ToListAsync();

                var incident = new ColdChainExcursionIncident
                {
                    IncidentCode = incidentCode,
                    LocationId = locationId,
                    ObservedTemperature = request.ObservedTemperature,
                    StartedAt = startedAt,
                    DetectedAt = now,
                    AffectedBagsCount = bagsToQuarantine.Count,
                    Status = ColdChainIncidentStatus.OPEN,
                    Reason = reason,
                    ReportedBy = userId,
                    CreatedAt = now
                };
                _context.ColdChainExcursionIncidents.Add(incident);

                var (minAllowed, maxAllowed, _) = ResolveAllowedRange(location.TargetTemperature);
                _context.StorageTemperatureLogs.Add(new StorageTemperatureLog
                {
                    LocationId = locationId,
                    RecordedTemperature = request.ObservedTemperature,
                    IsOutOfRange = request.ObservedTemperature < minAllowed || request.ObservedTemperature > maxAllowed,
                    RecordedBy = userId,
                    RecordedAt = now,
                    Notes = AuditLogHelper.TruncateSafe($"[Sự cố {incidentCode}] {reason}", 500)
                });

                var reservedBagIds = bagsToQuarantine
                    .Where(b => b.Status == BagStatus.RESERVED)
                    .Select(b => b.BagId)
                    .ToList();

                if (reservedBagIds.Count > 0)
                {
                    await ReleaseReservedAllocationsForExcursionAsync(reservedBagIds);
                }

                var bagReasonText = AuditLogHelper.TruncateSafe(
                    $"Phong tỏa do sự cố chuỗi lạnh {incidentCode} tại {locName} ({request.ObservedTemperature:0.#}°C): {reason}",
                    255) ?? $"Phong tỏa sự cố chuỗi lạnh {incidentCode}";

                foreach (var bag in bagsToQuarantine)
                {
                    var oldStatus = bag.Status;
                    bag.Status = BagStatus.LOCKED;
                    bag.BlockReasonCode = "TEMP_EXCURSION";
                    bag.DiscardReason = bagReasonText;

                    var bagAudit = new AuditLog
                    {
                        TableName = "blood_bags",
                        RecordId = bag.BagId,
                        ActionType = ActionType.STATUS_CHANGE,
                        OldState = JsonSerializer.Serialize(new { status = oldStatus.ToString(), locationId }),
                        NewState = JsonSerializer.Serialize(new
                        {
                            status = BagStatus.LOCKED.ToString(),
                            blockReasonCode = "TEMP_EXCURSION",
                            incidentCode,
                            observedTemperature = request.ObservedTemperature
                        }),
                        PerformedBy = userId,
                        IpAddress = ipAddress,
                        ChangeReason = bagReasonText,
                        CreatedAt = now
                    };
                    _context.AuditLogs.Add(bagAudit);
                    _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
                        bag.BagId,
                        oldStatus,
                        BagStatus.LOCKED,
                        userId,
                        bagAudit.LogId,
                        bagReasonText,
                        now,
                        reasonCode: "TEMP_EXCURSION",
                        temperature: request.ObservedTemperature));
                }

                _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
                    "cold_chain_excursion_incidents",
                    incident.IncidentId,
                    ActionType.INSERT,
                    new { },
                    new
                    {
                        incidentCode,
                        locationId,
                        locationName = locName,
                        observedTemperature = request.ObservedTemperature,
                        affectedBagsCount = bagsToQuarantine.Count,
                        reason
                    },
                    userId,
                    $"Lập biên bản sự cố chuỗi lạnh {incidentCode} tại '{locName}' ({request.ObservedTemperature:0.#}°C) và phong tỏa {bagsToQuarantine.Count} túi máu.",
                    ipAddress,
                    now));

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (incident, location);
            },
            "Không thể sinh mã sự cố chuỗi lạnh do nhiều yêu cầu đồng thời. Vui lòng thử lại.");

        var (savedIncident, savedLocation) = result;
        var savedLocName = $"{savedLocation.RefrigeratorName} - {savedLocation.ShelfNumber}";

        if (_notificationService != null)
        {
            try
            {
                await _notificationService.IngestForGroupAsync(new NotificationGroupIngestionRequest(
                    Title: $"[KHẨN CHUỖI LẠNH] Phong tỏa tủ {savedLocName} ({savedIncident.ObservedTemperature:0.#}°C)",
                    Content: $"Sự cố {savedIncident.IncidentCode}: Nhiệt độ tại '{savedLocName}' đo được {savedIncident.ObservedTemperature:0.#}°C (chuẩn {savedLocation.TargetTemperature:0.#}°C). Hệ thống đã tự động phong tỏa {savedIncident.AffectedBagsCount} túi máu. Nguyên nhân: {savedIncident.Reason}.",
                    NotificationType: "COLD_CHAIN_EXCURSION",
                    SourceModule: "Inventory",
                    RoleCodes: new[] { "BB_HEAD", "MGT", "INVENTORY_TECH" },
                    PermissionCode: "INVENTORY_VIEW",
                    SourceEventId: savedIncident.IncidentId,
                    DeduplicationKeyPrefix: $"cold-chain-excursion:{savedIncident.IncidentId}",
                    ResourceType: "STORAGE_LOCATION",
                    ResourceId: savedLocation.LocationId,
                    ActionPath: "/inventory/stock?tab=locations",
                    Priority: NotificationPriority.Critical,
                    EnqueueEmail: true,
                    EmailCategoryLabel: "Cảnh báo sự cố chuỗi lạnh",
                    EmailCtaLabel: "Xem danh sách tủ & sự cố",
                    RequiresAck: true));
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Không thể gửi thông báo khẩn sự cố chuỗi lạnh {IncidentCode}.", savedIncident.IncidentCode);
            }
        }

        var reporterName = await _context.Users
            .AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync();

        return new ColdChainExcursionIncidentDto
        {
            IncidentId = savedIncident.IncidentId,
            IncidentCode = savedIncident.IncidentCode,
            LocationId = savedIncident.LocationId,
            LocationName = savedLocName,
            TargetTemperature = savedLocation.TargetTemperature,
            ObservedTemperature = savedIncident.ObservedTemperature,
            StartedAt = savedIncident.StartedAt,
            DetectedAt = savedIncident.DetectedAt,
            AffectedBagsCount = savedIncident.AffectedBagsCount,
            Status = savedIncident.Status,
            Reason = savedIncident.Reason,
            ReportedBy = userId,
            ReportedByName = reporterName ?? $"NV #{userId}",
            CreatedAt = savedIncident.CreatedAt,
            Message = $"Đã lập biên bản sự cố {savedIncident.IncidentCode} và tự động phong tỏa {savedIncident.AffectedBagsCount} túi máu tại {savedLocName}."
        };
    }

    public async Task<List<ColdChainExcursionIncidentDto>> GetColdChainIncidentsAsync(Guid? locationId = null, string? status = null)
    {
        var query = _context.ColdChainExcursionIncidents
            .AsNoTracking()
            .Include(i => i.Location)
            .Include(i => i.ReportedByUser)
            .Include(i => i.ResolvedByUser)
            .AsQueryable();

        if (locationId.HasValue)
        {
            query = query.Where(i => i.LocationId == locationId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<ColdChainIncidentStatus>(status.Trim(), true, out var parsed))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Trạng thái sự cố '{status}' không hợp lệ.");
            }
            query = query.Where(i => i.Status == parsed);
        }

        var list = await query
            .OrderBy(i => i.Status == ColdChainIncidentStatus.OPEN ? 0 : 1)
            .ThenByDescending(i => i.DetectedAt)
            .Take(100)
            .ToListAsync();

        return list.Select(i => new ColdChainExcursionIncidentDto
        {
            IncidentId = i.IncidentId,
            IncidentCode = i.IncidentCode,
            LocationId = i.LocationId,
            LocationName = i.Location != null ? $"{i.Location.RefrigeratorName} - {i.Location.ShelfNumber}" : "—",
            TargetTemperature = i.Location?.TargetTemperature ?? 0m,
            ObservedTemperature = i.ObservedTemperature,
            StartedAt = i.StartedAt,
            DetectedAt = i.DetectedAt,
            AffectedBagsCount = i.AffectedBagsCount,
            Status = i.Status,
            Reason = i.Reason,
            ResolutionNotes = i.ResolutionNotes,
            ReportedBy = i.ReportedBy,
            ReportedByName = i.ReportedByUser?.FullName ?? $"NV #{i.ReportedBy}",
            ResolvedBy = i.ResolvedBy,
            ResolvedByName = i.ResolvedByUser?.FullName,
            ResolvedAt = i.ResolvedAt,
            CreatedAt = i.CreatedAt
        }).ToList();
    }

    public async Task<ColdChainExcursionIncidentDto> ResolveColdChainIncidentAsync(
        Guid incidentId,
        ResolveColdChainIncidentRequest request,
        Guid userId,
        string? ipAddress)
    {
        var notes = request.ResolutionNotes?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(notes))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Ghi chú kết quả khắc phục sự cố là bắt buộc.");
        }

        var incident = await _context.ColdChainExcursionIncidents
            .Include(i => i.Location)
            .Include(i => i.ReportedByUser)
            .FirstOrDefaultAsync(i => i.IncidentId == incidentId);

        if (incident == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy biên bản sự cố #{incidentId}.");
        }

        if (incident.Status == ColdChainIncidentStatus.RESOLVED)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Sự cố {incident.IncidentCode} đã được đóng trước đó.");
        }

        var now = DateTime.UtcNow;
        var locName = incident.Location != null
            ? $"{incident.Location.RefrigeratorName} - {incident.Location.ShelfNumber}"
            : "—";

        if (incident.Location != null)
        {
            var (minAllowed, maxAllowed, rangeLabel) = ResolveAllowedRange(incident.Location.TargetTemperature);
            if (request.PostRepairTemperature < minAllowed || request.PostRepairTemperature > maxAllowed)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Nhiệt độ đo lại sau khi sửa tủ ({request.PostRepairTemperature:0.#}°C) chưa đạt ngưỡng an toàn ({rangeLabel}) của '{locName}'. Chỉ có thể đóng sự cố khi tủ đã ổn định nhiệt độ.");
            }
        }

        incident.Status = ColdChainIncidentStatus.RESOLVED;
        incident.ResolutionNotes = AuditLogHelper.TruncateSafe(
            $"[Nhiệt độ sau sửa: {request.PostRepairTemperature:0.#}°C] {notes}",
            500);
        incident.ResolvedBy = userId;
        incident.ResolvedAt = now;

        _context.StorageTemperatureLogs.Add(new StorageTemperatureLog
        {
            LocationId = incident.LocationId,
            RecordedTemperature = request.PostRepairTemperature,
            IsOutOfRange = false,
            RecordedBy = userId,
            RecordedAt = now,
            Notes = AuditLogHelper.TruncateSafe($"[Khắc phục {incident.IncidentCode}] {notes}", 500)
        });

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "cold_chain_excursion_incidents",
            incident.IncidentId,
            ActionType.STATUS_CHANGE,
            new { status = ColdChainIncidentStatus.OPEN.ToString() },
            new
            {
                status = ColdChainIncidentStatus.RESOLVED.ToString(),
                postRepairTemperature = request.PostRepairTemperature,
                resolvedBy = userId,
                resolvedAt = now,
                resolutionNotes = notes
            },
            userId,
            $"Đóng biên bản sự cố chuỗi lạnh {incident.IncidentCode} tại '{locName}' (nhiệt độ đo lại: {request.PostRepairTemperature:0.#}°C). Các túi bị phong tỏa vẫn giữ trạng thái khóa chờ thẩm định từng túi.",
            ipAddress,
            now));

        await _context.SaveChangesAsync();

        var resolverName = await _context.Users
            .AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync();

        return new ColdChainExcursionIncidentDto
        {
            IncidentId = incident.IncidentId,
            IncidentCode = incident.IncidentCode,
            LocationId = incident.LocationId,
            LocationName = locName,
            TargetTemperature = incident.Location?.TargetTemperature ?? 0m,
            ObservedTemperature = incident.ObservedTemperature,
            StartedAt = incident.StartedAt,
            DetectedAt = incident.DetectedAt,
            AffectedBagsCount = incident.AffectedBagsCount,
            Status = incident.Status,
            Reason = incident.Reason,
            ResolutionNotes = incident.ResolutionNotes,
            ReportedBy = incident.ReportedBy,
            ReportedByName = incident.ReportedByUser?.FullName ?? $"NV #{incident.ReportedBy}",
            ResolvedBy = userId,
            ResolvedByName = resolverName ?? $"NV #{userId}",
            ResolvedAt = now,
            CreatedAt = incident.CreatedAt,
            Message = $"Đã cập nhật nhiệt độ sau sửa ({request.PostRepairTemperature:0.#}°C) và đóng sự cố {incident.IncidentCode}. Các túi bị phong tỏa vẫn giữ trạng thái Tạm khóa để thẩm định riêng từng túi."
        };
    }

    private async Task ReleaseReservedAllocationsForExcursionAsync(
        List<Guid> reservedBagIds)
    {
        var allocations = await _context.BloodAllocations
            .Include(a => a.Bag)
            .Include(a => a.Request)
                .ThenInclude(r => r!.Items)
            .Where(a => reservedBagIds.Contains(a.BagId) && a.Status == AllocationStatus.RESERVED)
            .ToListAsync();

        foreach (var alloc in allocations)
        {
            alloc.Status = AllocationStatus.CANCELLED;

            if (alloc.Request != null && alloc.Bag != null)
            {
                var item = alloc.Request.Items.FirstOrDefault(i => i.ComponentTypeId == alloc.Bag.ComponentTypeId);
                if (item != null)
                {
                    item.AllocatedUnits = Math.Max(0, item.AllocatedUnits - 1);
                    item.AllocatedVolumeMl = Math.Max(0, item.AllocatedVolumeMl - alloc.Bag.VolumeMl);
                    item.IsFulfilledWithinTolerance = false;
                }

                if (alloc.Request.Status == RequestStatus.READY)
                {
                    alloc.Request.Status = RequestStatus.PENDING;
                }
            }
        }
    }

    private static (decimal Min, decimal Max, string Label) ResolveAllowedRange(decimal targetTemp)
    {
        if (targetTemp <= -18.0m)
        {
            return (-80.0m, -18.0m, "≤ -18.0°C");
        }

        if (targetTemp >= 20.0m && targetTemp <= 24.0m)
        {
            return (20.0m, 24.0m, "20.0°C – 24.0°C");
        }

        if (targetTemp >= 2.0m && targetTemp <= 6.0m)
        {
            return (2.0m, 6.0m, "2.0°C – 6.0°C");
        }

        var min = targetTemp - 2.0m;
        var max = targetTemp + 2.0m;
        return (min, max, $"{min:0.#}°C – {max:0.#}°C");
    }

    private async Task<string> GenerateIncidentCodeAsync(DateTime nowUtc)
    {
        var localDate = VietnamClock.ConvertUtcToVietnam(nowUtc);
        var prefix = $"CCE-{localDate:yyyyMMdd}-";

        var existingCodes = await _context.ColdChainExcursionIncidents
            .Where(i => i.IncidentCode.StartsWith(prefix))
            .Select(i => i.IncidentCode)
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
        while (await _context.ColdChainExcursionIncidents.AnyAsync(i => i.IncidentCode == candidate))
        {
            seq++;
            candidate = $"{prefix}{seq:D4}";
        }

        return candidate;
    }
}
