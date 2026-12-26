using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Inventory.DTOs.BloodBags;
using HuyetMach175.Modules.Inventory.DTOs.Common;
using HuyetMach175.Modules.Inventory.Mappings;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using HuyetMach175.Modules.Inventory.Processing;

namespace HuyetMach175.Modules.Inventory.Services;

public class BloodBagsService : IBloodBagsService
{
    private readonly ApplicationDbContext _context;
    private readonly IMemoryCache? _cache;

    public BloodBagsService(ApplicationDbContext context, IMemoryCache? cache = null)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<ReceiveBloodBagResponse> ReceiveBloodBagAsync(ReceiveBloodBagRequest request, Guid userId, string? ipAddress)
    {
        if (string.IsNullOrWhiteSpace(request.Barcode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã barcode túi máu không được để trống.");
        }

        if (request.IntendedForPlatelets)
        {
            if (request.ReceivedTemperature < 20.0m || request.ReceivedTemperature > 24.0m)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Nhiệt độ tiếp nhận không đạt chuẩn tách tiểu cầu ({request.ReceivedTemperature:0.#}°C). Theo TT 26/2013/TT-BYT, túi máu toàn phần dự kiến tách tiểu cầu phải vận chuyển ở 20.0°C đến 24.0°C.");
            }
        }
        else if (request.ReceivedTemperature < 2.0m || request.ReceivedTemperature > 10.0m)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Nhiệt độ tiếp nhận không đạt chuẩn an toàn ({request.ReceivedTemperature:0.#}°C). Nhiệt độ vận chuyển/tiếp nhận túi máu phải nằm trong khoảng từ 2.0°C đến 10.0°C (hoặc chọn chế độ tách tiểu cầu 20.0°C–24.0°C).");
        }

        var normalizedBarcode = request.Barcode.Trim();

        var bloodBag = await _context.BloodBags
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .Include(b => b.Session)
                .ThenInclude(s => s!.TransportHandover)
            .FirstOrDefaultAsync(b => b.Barcode == normalizedBarcode);

        if (bloodBag == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy túi máu với mã barcode '{request.Barcode}'.");
        }

        if (bloodBag.Status != BagStatus.NEWLY_COLLECTED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Túi máu đang ở trạng thái '{bloodBag.Status}'. Chỉ túi máu mới thu gom ('NEWLY_COLLECTED') mới có thể tiếp nhận vào Viện.");
        }

        var nowUtc = DateTime.UtcNow;

        if (bloodBag.ExpiredAt <= nowUtc)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Túi máu '{bloodBag.Barcode}' đã hết hạn sử dụng, không thể tiếp nhận.");
        }

        if (request.IntendedForPlatelets && (nowUtc - bloodBag.CollectedAt).TotalHours > 8.0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Túi máu '{bloodBag.Barcode}' đã quá 8 giờ kể từ lúc thu gom ({(nowUtc - bloodBag.CollectedAt).TotalHours:0.#} giờ), không còn đạt điều kiện vận chuyển 20–24°C để tách tiểu cầu theo TT 26/2013/TT-BYT.");
        }

        if (bloodBag.Session != null && bloodBag.Session.Status != SessionStatus.COMPLETED)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Túi máu thuộc phiên lấy máu chưa hoàn tất, chưa thể tiếp nhận vào Viện.");
        }

        if (bloodBag.Session == null || bloodBag.Session.TransportHandoverId == null)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Túi máu '{bloodBag.Barcode}' chưa được đóng thùng và lập biên bản bàn giao vận chuyển từ điểm hiến, chưa thể tiếp nhận vào kho.");
        }

        var location = await _context.StorageLocations
            .FirstOrDefaultAsync(l => l.LocationId == request.StorageLocationId);

        await ValidateIntakeLocationAsync(location, request.StorageLocationId, bloodBag.ComponentType, "tiếp nhận", request.IntendedForPlatelets);

        var oldStatus = bloodBag.Status.ToString();
        var oldLocationId = bloodBag.LocationId;

        await using var transaction = await _context.Database.BeginTransactionAsync();

        bloodBag.LocationId = location!.LocationId;
        bloodBag.Status = BagStatus.READY_TESTING;

        var now = DateTime.UtcNow;

        var auditLog = new AuditLog
        {
            TableName = "blood_bags",
            RecordId = bloodBag.BagId,
            ActionType = ActionType.STATUS_CHANGE,
            OldState = JsonSerializer.Serialize(new { status = oldStatus, locationId = oldLocationId }),
            NewState = JsonSerializer.Serialize(new
            {
                status = BagStatus.READY_TESTING.ToString(),
                locationId = location.LocationId,
                receivedTemperature = request.ReceivedTemperature,
                intendedForPlatelets = request.IntendedForPlatelets
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = AuditLogHelper.TruncateSafe(
                $"Tiếp nhận túi máu về Viện{(request.IntendedForPlatelets ? " (dự kiến tách tiểu cầu 20–24°C)" : string.Empty)}. Nhiệt độ bàn giao: {request.ReceivedTemperature:0.#}°C. Vị trí lưu trữ: {location.RefrigeratorName} - {location.ShelfNumber}."),
            CreatedAt = now
        };
        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        var statusLog = new BloodBagStatusLog
        {
            BagId = bloodBag.BagId,
            FromStatus = BagStatus.NEWLY_COLLECTED,
            ToStatus = BagStatus.READY_TESTING,
            PerformedById = userId,
            AuditLogId = auditLog.LogId,
            Notes = AuditLogHelper.TruncateSafe(
                $"Tiếp nhận về Viện{(request.IntendedForPlatelets ? " (chờ tách PLT)" : string.Empty)}. Nhiệt độ: {request.ReceivedTemperature:0.#}°C"),
            ReasonCode = request.IntendedForPlatelets ? "INTAKE_INTERNAL_PLT" : "INTAKE_INTERNAL",
            Temperature = request.ReceivedTemperature,
            CreatedAt = now
        };
        _context.BloodBagStatusLogs.Add(statusLog);
        await _context.SaveChangesAsync();

        var transportHandover = bloodBag.Session.TransportHandover;
        if (transportHandover != null && transportHandover.Status != TransportHandoverStatus.RECEIVED)
        {
            var handoverId = transportHandover.TransportHandoverId;
            var hasRemainingUnreceivedBags = await _context.BloodBags.AnyAsync(b =>
                b.BagId != bloodBag.BagId &&
                b.Status == BagStatus.NEWLY_COLLECTED &&
                b.Session != null &&
                b.Session.TransportHandoverId == handoverId);

            if (!hasRemainingUnreceivedBags)
            {
                transportHandover.Status = TransportHandoverStatus.RECEIVED;
                transportHandover.ReceivedBy = userId;
                transportHandover.ReceivedAt = now;
                transportHandover.ReceivedTemperatureCelsius = request.ReceivedTemperature;

                _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
                    "transport_handover_records",
                    handoverId,
                    ActionType.STATUS_CHANGE,
                    new { status = TransportHandoverStatus.DISPATCHED.ToString() },
                    new
                    {
                        status = TransportHandoverStatus.RECEIVED.ToString(),
                        receivedBy = userId,
                        receivedAt = now,
                        receivedTemperatureCelsius = request.ReceivedTemperature
                    },
                    userId,
                    $"BBNK đã hoàn tất tiếp nhận toàn bộ túi máu trong thùng vận chuyển {transportHandover.HandoverCode} ({transportHandover.BoxCode}) vào kho biệt trữ.",
                    ipAddress,
                    now));

                await _context.SaveChangesAsync();
            }
        }

        await transaction.CommitAsync();

        return bloodBag.ToReceiveResponse(location, request.ReceivedTemperature, now, userId);
    }

    public async Task<RegisterExternalBloodBagResponse> RegisterExternalBloodBagAsync(RegisterExternalBloodBagRequest request, Guid userId, string? ipAddress)
    {
        var unitName = request.ExternalUnitName.Trim();
        var externalCode = request.ExternalCode.Trim();

        if (unitName.Length == 0 || externalCode.Length == 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Đơn vị cung cấp và mã túi của đơn vị ngoài không được để trống.");
        }

        if (request.ReceivedTemperature < 2.0m || request.ReceivedTemperature > 10.0m)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Nhiệt độ tiếp nhận không đạt chuẩn an toàn ({request.ReceivedTemperature:0.#}°C). Phải nằm trong khoảng từ 2.0°C đến 10.0°C.");
        }

        var now = DateTime.UtcNow;
        var collectedAt = ToUtc(request.CollectedAt);

        if (collectedAt > now.AddMinutes(5))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Thời gian thu thập không được ở tương lai.");
        }

        var wb = await _context.BloodComponentTypes
            .FirstOrDefaultAsync(ct => ct.TypeCode == ComponentCode.WB);

        if (wb == null)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Hệ thống chưa thiết lập loại chế phẩm máu toàn phần (WB).");
        }

        var expiredAt = collectedAt.AddDays(wb.LifeDays);
        if (expiredAt <= now)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Túi máu đã quá hạn sử dụng theo thời gian thu thập, không thể tiếp nhận.");
        }

        var location = await _context.StorageLocations
            .FirstOrDefaultAsync(l => l.LocationId == request.StorageLocationId);

        await ValidateIntakeLocationAsync(location, request.StorageLocationId, wb, "tiếp nhận ngoài viện");

        var locationName = $"{location!.RefrigeratorName} - {location.ShelfNumber}";

        var unitKey = unitName.ToLower();
        var codeKey = externalCode.ToLower();
        var duplicated = await _context.BloodBags.AnyAsync(b =>
            b.ExternalUnitName != null && b.ExternalCode != null &&
            b.ExternalUnitName.ToLower() == unitKey &&
            b.ExternalCode.ToLower() == codeKey);

        if (duplicated)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Túi mã '{externalCode}' của đơn vị '{unitName}' đã được tiếp nhận trước đó.");
        }

        var bloodType = request.BloodType!.Value;
        var rhFactor = request.RhFactor!.Value;

        var bag = new BloodBag
        {
            // Barcode tạm, thay bằng EXT-... ngay sau khi có BagId (cùng transaction).
            Barcode = $"EXT-TMP-{Guid.NewGuid():N}",
            SessionId = null,
            ParentBagId = null,
            ComponentTypeId = wb.ComponentTypeId,
            LocationId = location.LocationId,
            BloodType = bloodType,
            RhFactor = rhFactor,
            VolumeMl = request.VolumeMl,
            CollectedAt = collectedAt,
            ExpiredAt = expiredAt,
            Status = BagStatus.READY_TESTING,
            ExternalUnitName = unitName,
            ExternalCode = externalCode,
            CreatedAt = now
        };

        await using var transaction = await _context.Database.BeginTransactionAsync();

        try
        {
            _context.BloodBags.Add(bag);
            await _context.SaveChangesAsync();

            bag.Barcode = BagRules.ExternalBarcode(collectedAt, bag.BagId);

            var bloodGroup = InventoryProcessing.FormatBloodGroup(bloodType, rhFactor);

            var externalChangeReason = AuditLogHelper.TruncateSafe(
                $"Tiếp nhận túi máu ngoài từ '{unitName}' (mã gốc: {externalCode}). Nhiệt độ bàn giao: {request.ReceivedTemperature:0.#}°C. Vị trí lưu trữ: {locationName}.");

            var externalAuditLog = new AuditLog
            {
                TableName = "blood_bags",
                RecordId = bag.BagId,
                ActionType = ActionType.INSERT,
                OldState = JsonSerializer.Serialize(new { }),
                NewState = JsonSerializer.Serialize(new
                {
                    barcode = bag.Barcode,
                    status = BagStatus.READY_TESTING.ToString(),
                    bloodGroup,
                    volumeMl = bag.VolumeMl,
                    externalUnitName = unitName,
                    externalCode,
                    locationId = location.LocationId,
                    receivedTemperature = request.ReceivedTemperature
                }),
                PerformedBy = userId,
                IpAddress = ipAddress,
                ChangeReason = externalChangeReason,
                CreatedAt = now
            };

            _context.AuditLogs.Add(externalAuditLog);
            _context.BloodBagStatusLogs.Add(AuditLogHelper.CreateBagStatusLog(
                bag.BagId,
                BagStatus.READY_TESTING,
                BagStatus.READY_TESTING,
                userId,
                externalAuditLog.LogId,
                externalChangeReason,
                now,
                reasonCode: "INTAKE_EXTERNAL",
                temperature: request.ReceivedTemperature));

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return new RegisterExternalBloodBagResponse
            {
                BagId = bag.BagId,
                Barcode = bag.Barcode,
                ComponentTypeName = wb.TypeName,
                BloodGroup = bloodGroup,
                VolumeMl = bag.VolumeMl,
                Status = bag.Status.ToString(),
                ExternalUnitName = unitName,
                ExternalCode = externalCode,
                StorageLocationId = location.LocationId,
                StorageLocationName = locationName,
                ReceivedTemperature = request.ReceivedTemperature,
                CollectedAt = bag.CollectedAt,
                ExpiredAt = bag.ExpiredAt,
                ReceivedAt = now,
                ReceivedBy = userId,
                Message = $"Đã khởi tạo mã {bag.Barcode}. Túi máu ở trạng thái READY_TESTING, sẵn sàng xét nghiệm."
            };
        }
        catch (DbUpdateException)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Không thể lưu túi máu: mã '{externalCode}' của đơn vị '{unitName}' có thể vừa được tiếp nhận bởi người khác.");
        }
    }

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    public async Task<PagedResult<BloodBagDto>> GetBloodBagsAsync(BloodBagFilterDto filter)
    {
        if (filter.PageNumber < 1)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Số trang (pageNumber) phải lớn hơn hoặc bằng 1.");
        }

        if (filter.PageSize < 1 || filter.PageSize > 100)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Kích thước trang (pageSize) phải nằm trong khoảng từ 1 đến 100.");
        }

        var query = _context.BloodBags
            .AsNoTracking()
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .Include(b => b.ParentBag)
            .Include(b => b.Session)
                .ThenInclude(s => s!.TransportHandover)
            .ApplyFilter(filter);

        var totalCount = await query.CountAsync();

        var entities = await query
            .OrderByDescending(b => b.CollectedAt)
            .ThenByDescending(b => b.BagId)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        return new PagedResult<BloodBagDto>
        {
            Items = entities.Select(b => b.ToDto()).ToList(),
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<BloodBagScanResponse> ScanBloodBagAsync(string barcode)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã barcode túi máu không được để trống.");
        }

        var normalizedBarcode = barcode.Trim();

        var bagEntry = await _context.BloodBags
            .AsNoTracking()
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .Where(b => b.Barcode == normalizedBarcode)
            .Select(b => new { Bag = b, RowVersion = EF.Property<uint>(b, "xmin") })
            .FirstOrDefaultAsync();

        if (bagEntry == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy túi máu với mã barcode '{barcode}'.");
        }

        var bag = bagEntry.Bag;

        var logs = await _context.BloodBagStatusLogs
            .AsNoTracking()
            .Where(l => l.BagId == bag.BagId)
            .OrderBy(l => l.CreatedAt)
            .ToListAsync();

        var response = bag.ToScanResponse(logs);
        response.RowVersion = bagEntry.RowVersion;
        if (bag.Status == BagStatus.LOCKED)
        {
            var unlockContext = await LoadUnlockContextAsync(bag);
            response.CanUnlock = unlockContext.CanUnlock;
            response.CanUnlockToAvailable = unlockContext.CanUnlockToAvailable;
            response.UnlockBlockReason = unlockContext.GetUnlockBlockReason();
        }

        return response;
    }

    private async Task<BloodBagUnlockContext> LoadUnlockContextAsync(BloodBag bag)
    {
        var hasActiveDisposal = await _context.BloodDisposalItems
            .AsNoTracking()
            .AnyAsync(i => i.BagId == bag.BagId && i.DisposalRecord != null &&
                           (i.DisposalRecord.Status == DisposalStatus.PENDING_APPROVAL ||
                            i.DisposalRecord.Status == DisposalStatus.APPROVED));

        var parentBagId = bag.ParentBagId;
        var labTests = await _context.BloodTestResults
            .AsNoTracking()
            .Where(tr => tr.BagId == bag.BagId || (parentBagId.HasValue && tr.BagId == parentBagId.Value))
            .Select(tr => new
            {
                tr.OverallConclusion,
                tr.HivResult,
                tr.HbvResult,
                tr.HcvResult,
                tr.SyphilisResult,
                tr.IrregularAntibody
            })
            .ToListAsync();

        var hasFailedOrPositiveLabTest = labTests.Any(tr =>
            tr.OverallConclusion == OverallConclusion.FAILED ||
            tr.HivResult == TestResult.POSITIVE ||
            tr.HbvResult == TestResult.POSITIVE ||
            tr.HcvResult == TestResult.POSITIVE ||
            tr.SyphilisResult == TestResult.POSITIVE ||
            tr.IrregularAntibody == TestResult.POSITIVE);

        var hasPassedLabTest = !hasFailedOrPositiveLabTest &&
            labTests.Any(tr => tr.OverallConclusion == OverallConclusion.PASSED);

        var returnActions = await _context.BloodReturns
            .AsNoTracking()
            .Where(br => br.Allocation != null && br.Allocation.BagId == bag.BagId)
            .Select(br => br.FinalAction)
            .ToListAsync();

        var hasDiscardReturn = returnActions.Any(a => a == ReturnFinalAction.DISCARD);
        var hasPendingReturnInspection = returnActions.Any(a => a == ReturnFinalAction.PENDING_INSPECTION);
        var isExternalBag = !string.IsNullOrWhiteSpace(bag.ExternalUnitName);

        return new BloodBagUnlockContext(
            hasActiveDisposal,
            hasFailedOrPositiveLabTest,
            hasPassedLabTest,
            hasDiscardReturn,
            hasPendingReturnInspection,
            isExternalBag);
    }

    public async Task<TransitionBagStatusResponse> TransitionStatusAsync(TransitionBagStatusRequest request, Guid userId, string? ipAddress)
    {
        if (string.IsNullOrWhiteSpace(request.Barcode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã barcode túi máu không được để trống.");
        }

        var normalizedBarcode = request.Barcode.Trim();
        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? null
            : $"bag-transition-idem:{userId}:{request.IdempotencyKey.Trim()}";

        if (idempotencyKey != null && _cache != null &&
            _cache.TryGetValue(idempotencyKey, out TransitionBagStatusResponse? cachedResult) &&
            cachedResult != null)
        {
            return cachedResult;
        }

        var bag = await _context.BloodBags
            .Include(b => b.ComponentType)
            .Include(b => b.Location)
            .FirstOrDefaultAsync(b => b.Barcode == normalizedBarcode);

        if (bag == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy túi máu với mã barcode '{request.Barcode}'.");
        }

        if (request.ExpectedCurrentStatus.HasValue && bag.Status != request.ExpectedCurrentStatus.Value)
        {
            throw new HttpException(
                StatusCodes.Status409Conflict,
                $"Trạng thái túi máu '{bag.Barcode}' đã thay đổi từ '{BloodBagMappings.FormatLifecycleStatusLabel(request.ExpectedCurrentStatus.Value)}' sang '{BloodBagMappings.FormatLifecycleStatusLabel(bag.Status)}' trước khi đồng bộ. Vui lòng quét lại túi máu.");
        }

        var currentRowVersion = _context.Entry(bag).Property<uint>("xmin").CurrentValue;
        if (request.ExpectedRowVersion.HasValue && currentRowVersion != request.ExpectedRowVersion.Value)
        {
            throw new HttpException(
                StatusCodes.Status409Conflict,
                $"Dữ liệu túi máu '{bag.Barcode}' đã được cập nhật bởi thao tác khác trong thời gian ngoại tuyến. Vui lòng quét lại túi máu trước khi thực hiện.");
        }

        var now = DateTime.UtcNow;

        var unlockContext = bag.Status == BagStatus.LOCKED
            ? await LoadUnlockContextAsync(bag)
            : BloodBagUnlockContext.Empty;

        // Validate state machine guardrails
        BloodBagTransitionRules.ValidateTransition(bag, request.TargetStatus, unlockContext, request.Notes, now);

        // Validate storage location and zone compatibility
        StorageLocation? newLocation = null;
        if (request.StorageLocationId.HasValue)
        {
            newLocation = await _context.StorageLocations.FirstOrDefaultAsync(l => l.LocationId == request.StorageLocationId.Value);
            if (newLocation == null)
            {
                throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ với ID {request.StorageLocationId.Value}.");
            }
            if (!newLocation.IsActive)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí lưu trữ '{newLocation.RefrigeratorName} - {newLocation.ShelfNumber}' đang bị vô hiệu hóa hoặc bảo trì.");
            }
            if (newLocation.IsFull && bag.LocationId != newLocation.LocationId)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí lưu trữ '{newLocation.RefrigeratorName} - {newLocation.ShelfNumber}' hiện đã đầy.");
            }
        }

        if (request.TargetStatus is BagStatus.ISSUED or BagStatus.TRANSFUSED or BagStatus.DISCARDED)
        {
            if (request.StorageLocationId.HasValue)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Không thể chỉ định vị trí tủ lưu trữ khi chuyển túi máu sang trạng thái '{BloodBagMappings.FormatLifecycleStatusLabel(request.TargetStatus)}' ({request.TargetStatus}).");
            }
        }
        else if (request.TargetStatus == BagStatus.LOCKED)
        {
            if (newLocation != null)
            {
                if (!BagRules.IsZoneCompatibleWithStatus(newLocation.Zone, BagStatus.LOCKED))
                {
                    var locName = $"{newLocation.RefrigeratorName} - {newLocation.ShelfNumber}";
                    throw new HttpException(StatusCodes.Status400BadRequest,
                        $"Vị trí '{locName}' thuộc phân khu '{BagRules.StorageZoneHint(newLocation.Zone)}' ({newLocation.Zone}). Khi chỉ định vị trí mới cho túi máu tạm khóa (LOCKED), bắt buộc chọn tủ thuộc phân khu {BagRules.StorageZoneHint(StorageZone.DISPOSAL_HOLD)} ({StorageZone.DISPOSAL_HOLD}).");
                }

                if (newLocation.LocationId != bag.LocationId)
                {
                    await EnsureLocationHasCapacityAsync(newLocation);
                }
            }
        }
        else if (BagRules.GetRequiredZone(request.TargetStatus) is StorageZone requiredZone)
        {
            var effectiveLocation = newLocation ?? bag.Location;
            if (effectiveLocation == null)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Vui lòng chọn vị trí tủ lưu trữ thuộc phân khu {BagRules.StorageZoneHint(requiredZone)} ({requiredZone}) khi chuyển túi máu sang trạng thái '{BloodBagMappings.FormatLifecycleStatusLabel(request.TargetStatus)}' ({request.TargetStatus}).");
            }

            var effectiveLocName = $"{effectiveLocation.RefrigeratorName} - {effectiveLocation.ShelfNumber}";
            if (!BagRules.IsZoneCompatibleWithStatus(effectiveLocation.Zone, request.TargetStatus))
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Vị trí '{effectiveLocName}' thuộc phân khu '{BagRules.StorageZoneHint(effectiveLocation.Zone)}' ({effectiveLocation.Zone}) không hợp lệ cho trạng thái '{BloodBagMappings.FormatLifecycleStatusLabel(request.TargetStatus)}' ({request.TargetStatus}). Bắt buộc phải chuyển sang tủ thuộc phân khu {BagRules.StorageZoneHint(requiredZone)} ({requiredZone}).");
            }

            if (!BagRules.IsStorageSuitable(bag.ComponentType, effectiveLocation.TargetTemperature))
            {
                var componentLabel = bag.ComponentType?.TypeName ?? bag.ComponentType?.TypeCode.ToString() ?? "máu toàn phần";
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Vị trí '{effectiveLocName}' ({effectiveLocation.TargetTemperature:0.#}°C) không phù hợp để bảo quản {componentLabel} (cần {BagRules.StorageHint(bag.ComponentType)}).");
            }
            if (newLocation != null && newLocation.LocationId != bag.LocationId)
            {
                await EnsureLocationHasCapacityAsync(newLocation);
            }
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var oldStatus = bag.Status;
        var oldLocationId = bag.LocationId;

        bag.Status = request.TargetStatus;

        if (request.StorageLocationId.HasValue)
        {
            bag.LocationId = request.StorageLocationId.Value;
            bag.Location = newLocation;
        }
        else if (request.TargetStatus is BagStatus.ISSUED or BagStatus.TRANSFUSED or BagStatus.DISCARDED)
        {
            bag.LocationId = null;
            bag.Location = null;
        }

        // 1. Dual-Logging: System-wide audit log
        var auditLog = new AuditLog
        {
            TableName = "blood_bags",
            RecordId = bag.BagId,
            ActionType = ActionType.STATUS_CHANGE,
            OldState = JsonSerializer.Serialize(new { status = oldStatus.ToString(), locationId = oldLocationId }),
            NewState = JsonSerializer.Serialize(new { status = bag.Status.ToString(), locationId = bag.LocationId }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = $"Chuyển trạng thái túi máu {bag.Barcode} từ {BloodBagMappings.FormatLifecycleStatusLabel(oldStatus)} sang {BloodBagMappings.FormatLifecycleStatusLabel(bag.Status)}." +
                           (string.IsNullOrWhiteSpace(request.Notes) ? "" : $" Ghi chú: {request.Notes.Trim()}"),
            CreatedAt = now
        };
        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        // 2. Dual-Logging: Lifecycle status log linked to audit log
        var statusLog = new BloodBagStatusLog
        {
            BagId = bag.BagId,
            FromStatus = oldStatus,
            ToStatus = bag.Status,
            PerformedById = userId,
            AuditLogId = auditLog.LogId,
            Notes = request.Notes?.Trim(),
            CreatedAt = now
        };
        _context.BloodBagStatusLogs.Add(statusLog);
        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        var response = new TransitionBagStatusResponse
        {
            Barcode = bag.Barcode,
            PreviousStatus = oldStatus.ToString(),
            PreviousStatusLabel = BloodBagMappings.FormatLifecycleStatusLabel(oldStatus),
            CurrentStatus = bag.Status.ToString(),
            CurrentStatusLabel = BloodBagMappings.FormatLifecycleStatusLabel(bag.Status),
            LocationZone = bag.Location?.Zone,
            RequiresZoneRelocation = bag.RequiresZoneRelocation(),
            StorageLocation = bag.Location != null
                ? new StorageLocationSummaryDto
                {
                    LocationId = bag.Location.LocationId,
                    LocationName = $"{bag.Location.RefrigeratorName} - {bag.Location.ShelfNumber}",
                    Zone = bag.Location.Zone
                }
                : null,
            UpdatedAt = now,
            Message = $"Cập nhật trạng thái túi máu thành công sang '{BloodBagMappings.FormatLifecycleStatusLabel(bag.Status)}'."
        };

        if (idempotencyKey != null && _cache != null)
        {
            _cache.Set(idempotencyKey, response, TimeSpan.FromHours(2));
        }

        return response;
    }

    public async Task<RecentStatusLogsResponse> GetRecentStatusLogsAsync(int limit)
    {
        var clampedLimit = Math.Clamp(limit <= 0 ? 10 : limit, 1, 100);

        var logs = await _context.BloodBagStatusLogs
            .AsNoTracking()
            .Include(l => l.BloodBag)
            .Include(l => l.PerformedByUser)
            .OrderByDescending(l => l.CreatedAt)
            .Take(clampedLimit)
            .ToListAsync();

        return new RecentStatusLogsResponse
        {
            Total = logs.Count,
            Items = logs.Select(l => l.ToRecentLogDto()).ToList()
        };
    }

    private async Task ValidateIntakeLocationAsync(
        StorageLocation? location,
        Guid locationId,
        BloodComponentType? componentType,
        string intakeLabel,
        bool intendedForPlatelets = false)
    {
        if (location == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy vị trí lưu trữ với ID {locationId}.");
        }

        var locationName = $"{location.RefrigeratorName} - {location.ShelfNumber}";

        if (!location.IsActive)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí lưu trữ '{locationName}' đang bị vô hiệu hóa hoặc bảo trì.");
        }

        if (location.IsFull)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, $"Vị trí lưu trữ '{locationName}' hiện đã đầy.");
        }

        await EnsureLocationHasCapacityAsync(location);

        if (!BagRules.IsZoneCompatibleWithStatus(location.Zone, BagStatus.READY_TESTING))
        {
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Vị trí '{locationName}' thuộc phân khu '{BagRules.StorageZoneHint(location.Zone)}' ({location.Zone}). Túi máu {intakeLabel} (READY_TESTING) bắt buộc phải lưu trữ tại tủ phân khu Biệt trữ chờ xét nghiệm (QUARANTINE).");
        }

        if (intendedForPlatelets)
        {
            if (location.TargetTemperature < 20.0m || location.TargetTemperature > 24.0m)
            {
                throw new HttpException(StatusCodes.Status400BadRequest,
                    $"Vị trí '{locationName}' ({location.TargetTemperature:0.#}°C) không phù hợp để biệt trữ túi máu chờ tách tiểu cầu (cần tủ Biệt trữ 20°C đến 24°C).");
            }
            return;
        }

        if (!BagRules.IsStorageSuitable(componentType, location.TargetTemperature))
        {
            var componentLabel = componentType?.TypeName ?? componentType?.TypeCode.ToString() ?? "máu toàn phần";
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Vị trí '{locationName}' ({location.TargetTemperature:0.#}°C) không phù hợp để bảo quản {componentLabel} (cần {BagRules.StorageHint(componentType)}).");
        }
    }

    private async Task EnsureLocationHasCapacityAsync(StorageLocation location, int incomingCount = 1)
    {
        if (!location.MaxCapacity.HasValue)
        {
            return;
        }

        var activeStatuses = BloodComponentStorageRules.ActiveStorageStatuses;
        var currentCount = await _context.BloodBags.CountAsync(b =>
            b.LocationId == location.LocationId && activeStatuses.Contains(b.Status));

        if (currentCount + incomingCount > location.MaxCapacity.Value)
        {
            var locationName = $"{location.RefrigeratorName} - {location.ShelfNumber}";
            throw new HttpException(StatusCodes.Status400BadRequest,
                $"Ngăn tủ '{locationName}' đã đạt sức chứa tối đa ({currentCount}/{location.MaxCapacity.Value} túi). Vui lòng chọn ngăn tủ khác.");
        }
    }
}