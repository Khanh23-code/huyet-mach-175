using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.TransportHandovers;
using HuyetMach175.Modules.Donation.Mappings;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Donation.Services;

public class TransportHandoversService : ITransportHandoversService
{
    private readonly ApplicationDbContext _context;
    private readonly IAuditContextAccessor? _auditContext;

    public TransportHandoversService(ApplicationDbContext context, IAuditContextAccessor? auditContext = null)
    {
        _context = context;
        _auditContext = auditContext;
    }

    public async Task<List<EligibleTransportSessionDto>> GetEligibleSessionsAsync(Guid? campaignId, DateOnly? date)
    {
        var query = _context.DonationSessions
            .AsNoTracking()
            .Include(s => s.Appointment)
                .ThenInclude(a => a!.Donor)
            .Include(s => s.Appointment)
                .ThenInclude(a => a!.CampaignSlot)
                    .ThenInclude(cs => cs!.Campaign)
            .Include(s => s.BloodBags)
            .Where(s =>
                s.Status == SessionStatus.COMPLETED &&
                s.TransportHandoverId == null &&
                s.BloodBags.Any(b => b.ParentBagId == null && b.Status == BagStatus.NEWLY_COLLECTED));

        if (campaignId.HasValue)
        {
            query = query.Where(s =>
                s.Appointment != null &&
                s.Appointment.CampaignSlot != null &&
                s.Appointment.CampaignSlot.CampaignId == campaignId.Value);
        }

        if (date.HasValue)
        {
            query = query.Where(s => s.Appointment != null && s.Appointment.AppointmentDate == date.Value);
        }

        var sessions = await query
            .OrderByDescending(s => s.CompletedAt ?? s.CreatedAt)
            .Take(100)
            .ToListAsync();

        return sessions.Select(s =>
        {
            var bag = s.BloodBags.First(b => b.ParentBagId == null);
            return new EligibleTransportSessionDto
            {
                SessionId = s.SessionId,
                CampaignId = s.Appointment?.CampaignSlot?.CampaignId,
                CampaignName = s.Appointment?.CampaignSlot?.Campaign?.CampaignName,
                DonorName = s.Appointment?.Donor?.FullName ?? string.Empty,
                BagBarcode = bag.Barcode,
                BloodGroup = BloodBagLabel.GroupLabel(bag.BloodType, bag.RhFactor),
                VolumeMl = bag.VolumeMl,
                BagLotNumber = bag.BagLotNumber,
                CompletedAt = s.CompletedAt,
                IsSlowCollectionWarning = s.IsSlowCollectionWarning
            };
        }).ToList();
    }

    public async Task<List<TransportHandoverDto>> GetHandoversAsync(Guid? campaignId, string? status, DateOnly? date)
    {
        var query = _context.TransportHandoverRecords
            .AsNoTracking()
            .Include(r => r.Campaign)
            .Include(r => r.DispatchedByUser)
            .Include(r => r.ReceivedByUser)
            .Include(r => r.Sessions)
                .ThenInclude(s => s.Appointment)
                    .ThenInclude(a => a!.Donor)
            .Include(r => r.Sessions)
                .ThenInclude(s => s.BloodBags)
            .AsQueryable();

        if (campaignId.HasValue)
        {
            query = query.Where(r => r.CampaignId == campaignId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<TransportHandoverStatus>(status.Trim(), true, out var parsedStatus))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Trạng thái biên bản vận chuyển '{status}' không hợp lệ.");
            }
            query = query.Where(r => r.Status == parsedStatus);
        }

        if (date.HasValue)
        {
            var startUtc = DateTime.SpecifyKind(date.Value.ToDateTime(TimeOnly.MinValue).AddHours(-7), DateTimeKind.Utc);
            var endUtc = startUtc.AddDays(1);
            query = query.Where(r => r.DispatchedAt >= startUtc && r.DispatchedAt < endUtc);
        }

        var records = await query
            .OrderByDescending(r => r.DispatchedAt)
            .Take(50)
            .ToListAsync();

        return records.Select(ToDto).ToList();
    }

    public async Task<TransportHandoverDto> CreateHandoverAsync(CreateTransportHandoverRequest request, Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status401Unauthorized, "Không tìm thấy thông tin người bàn giao.");
        }

        var boxCode = request.BoxCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(boxCode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã thùng lạnh vận chuyển không được để trống.");
        }

        ValidateTemperature(request.TemperatureMode, request.DispatchedTemperatureCelsius, "đóng thùng xuất điểm hiến");

        var distinctIds = request.SessionIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vui lòng chọn ít nhất 1 phiên/túi máu để đóng thùng.");
        }

        var now = DateTime.UtcNow;

        return await PostgresExceptionHelper.ExecuteWithUniqueRetryAsync(
            _context,
            async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                var sessions = await _context.DonationSessions
                    .Include(s => s.Appointment)
                        .ThenInclude(a => a!.Donor)
                    .Include(s => s.Appointment)
                        .ThenInclude(a => a!.CampaignSlot)
                    .Include(s => s.BloodBags)
                    .Where(s => distinctIds.Contains(s.SessionId))
                    .ToListAsync();

                if (sessions.Count != distinctIds.Count)
                {
                    throw new HttpException(StatusCodes.Status404NotFound, "Một hoặc nhiều phiên lấy máu không tồn tại.");
                }

                var notCompleted = sessions.Where(s => s.Status != SessionStatus.COMPLETED).ToList();
                if (notCompleted.Count > 0)
                {
                    throw new HttpException(StatusCodes.Status400BadRequest, "Chỉ được đóng thùng vận chuyển các phiên lấy máu đã hoàn tất (COMPLETED).");
                }

                var alreadyPacked = sessions.Where(s => s.TransportHandoverId != null).ToList();
                if (alreadyPacked.Count > 0)
                {
                    throw new HttpException(StatusCodes.Status409Conflict, "Một hoặc nhiều phiên lấy máu đã nằm trong biên bản vận chuyển khác.");
                }

                var invalidBags = sessions
                    .Where(s => !s.BloodBags.Any(b => b.ParentBagId == null && b.Status == BagStatus.NEWLY_COLLECTED))
                    .ToList();
                if (invalidBags.Count > 0)
                {
                    throw new HttpException(StatusCodes.Status400BadRequest, "Một hoặc nhiều phiên không còn túi máu ở trạng thái mới thu gom (NEWLY_COLLECTED).");
                }

                var inferredCampaignId = request.CampaignId
                    ?? sessions.Select(s => s.Appointment?.CampaignSlot?.CampaignId).FirstOrDefault(id => id.HasValue);

                var handoverCode = await GenerateHandoverCodeAsync(now);

                var record = new TransportHandoverRecord
                {
                    HandoverCode = handoverCode,
                    CampaignId = inferredCampaignId,
                    BoxCode = boxCode,
                    TemperatureMode = request.TemperatureMode,
                    DispatchedTemperatureCelsius = request.DispatchedTemperatureCelsius,
                    Status = TransportHandoverStatus.DISPATCHED,
                    DispatchedBy = userId,
                    DispatchedAt = now,
                    Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim()
                };

                _context.TransportHandoverRecords.Add(record);
                await _context.SaveChangesAsync();

                foreach (var session in sessions)
                {
                    session.TransportHandoverId = record.TransportHandoverId;
                }

                var totalVolumeMl = sessions.Sum(s => s.BloodBags.First(b => b.ParentBagId == null).VolumeMl);
                _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
                    "transport_handover_records",
                    record.TransportHandoverId,
                    ActionType.INSERT,
                    null,
                    new
                    {
                        handoverCode = record.HandoverCode,
                        boxCode = record.BoxCode,
                        temperatureMode = record.TemperatureMode.ToString(),
                        dispatchedTemperatureCelsius = record.DispatchedTemperatureCelsius,
                        totalBags = sessions.Count,
                        totalVolumeMl,
                        barcodes = sessions.Select(s => s.BloodBags.First(b => b.ParentBagId == null).Barcode).ToList()
                    },
                    userId,
                    $"Lập biên bản đóng thùng vận chuyển {record.HandoverCode} (Thùng {record.BoxCode}, {record.DispatchedTemperatureCelsius:0.#}°C, {sessions.Count} túi / {totalVolumeMl} ml).",
                    _auditContext?.GetClientIpAddress(),
                    now));

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                var loaded = await _context.TransportHandoverRecords
                    .AsNoTracking()
                    .Include(r => r.Campaign)
                    .Include(r => r.DispatchedByUser)
                    .Include(r => r.ReceivedByUser)
                    .Include(r => r.Sessions)
                        .ThenInclude(s => s.Appointment)
                            .ThenInclude(a => a!.Donor)
                    .Include(r => r.Sessions)
                        .ThenInclude(s => s.BloodBags)
                    .FirstAsync(r => r.TransportHandoverId == record.TransportHandoverId);

                return ToDto(loaded);
            },
            "Không thể sinh mã biên bản vận chuyển do có nhiều yêu cầu đồng thời. Vui lòng thử lại.");
    }

    public async Task<TransportHandoverDto> ReceiveHandoverAsync(Guid handoverId, ReceiveTransportHandoverRequest request, Guid userId)
    {
        if (handoverId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "ID biên bản vận chuyển không hợp lệ.");
        }

        var record = await _context.TransportHandoverRecords
            .Include(r => r.Campaign)
            .Include(r => r.DispatchedByUser)
            .Include(r => r.ReceivedByUser)
            .Include(r => r.Sessions)
                .ThenInclude(s => s.Appointment)
                    .ThenInclude(a => a!.Donor)
            .Include(r => r.Sessions)
                .ThenInclude(s => s.BloodBags)
            .FirstOrDefaultAsync(r => r.TransportHandoverId == handoverId);

        if (record == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy biên bản vận chuyển #{handoverId}.");
        }

        if (record.Status == TransportHandoverStatus.RECEIVED)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Biên bản vận chuyển {record.HandoverCode} đã được BBNK xác nhận tiếp nhận trước đó.");
        }

        ValidateTemperature(record.TemperatureMode, request.ReceivedTemperatureCelsius, "tiếp nhận tại Ngân hàng máu", allowTransportRange: true);

        var now = DateTime.UtcNow;
        record.Status = TransportHandoverStatus.RECEIVED;
        record.ReceivedBy = userId;
        record.ReceivedAt = now;
        record.ReceivedTemperatureCelsius = request.ReceivedTemperatureCelsius;
        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            record.Notes = string.IsNullOrWhiteSpace(record.Notes)
                ? $"[BBNK nhận]: {request.Notes.Trim()}"
                : AuditLogHelper.TruncateSafe($"{record.Notes} | [BBNK nhận]: {request.Notes.Trim()}", 500);
        }

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "transport_handover_records",
            record.TransportHandoverId,
            ActionType.STATUS_CHANGE,
            new { status = TransportHandoverStatus.DISPATCHED.ToString() },
            new
            {
                status = record.Status.ToString(),
                receivedBy = userId,
                receivedAt = now,
                receivedTemperatureCelsius = record.ReceivedTemperatureCelsius
            },
            userId,
            $"BBNK xác nhận tiếp nhận thùng vận chuyển {record.HandoverCode} ({record.BoxCode}) ở nhiệt độ {record.ReceivedTemperatureCelsius:0.#}°C.",
            _auditContext?.GetClientIpAddress(),
            now));

        await _context.SaveChangesAsync();

        var receivedByName = await _context.Users
            .AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync();

        var dto = ToDto(record);
        dto.ReceivedByName = receivedByName;
        return dto;
    }

    private static void ValidateTemperature(
        TransportTemperatureMode mode,
        decimal temperature,
        string stageLabel,
        bool allowTransportRange = false)
    {
        if (mode == TransportTemperatureMode.AMBIENT_20_TO_24_PLT)
        {
            if (temperature < 20.0m || temperature > 24.0m)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Nhiệt độ {stageLabel} ({temperature:0.#}°C) không đạt chuẩn tách tiểu cầu 20.0°C – 24.0°C theo TT 26/2013/TT-BYT.");
            }
            return;
        }

        var maxTemp = allowTransportRange ? 10.0m : 6.0m;
        if (temperature < 2.0m || temperature > maxTemp)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Nhiệt độ {stageLabel} ({temperature:0.#}°C) không đạt chuẩn bảo quản lạnh 2.0°C – {maxTemp:0.#}°C theo TT 26/2013/TT-BYT.");
        }
    }

    private async Task<string> GenerateHandoverCodeAsync(DateTime nowUtc)
    {
        var localDate = VietnamClock.ConvertUtcToVietnam(nowUtc);
        var prefix = $"TRP-{localDate:yyyyMMdd}-";

        var existingCodes = await _context.TransportHandoverRecords
            .Where(r => r.HandoverCode.StartsWith(prefix))
            .Select(r => r.HandoverCode)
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
        while (await _context.TransportHandoverRecords.AnyAsync(r => r.HandoverCode == candidate))
        {
            seq++;
            candidate = $"{prefix}{seq:D4}";
        }

        return candidate;
    }

    private static TransportHandoverDto ToDto(TransportHandoverRecord r)
    {
        var items = r.Sessions
            .Select(s =>
            {
                var bag = s.BloodBags.FirstOrDefault(b => b.ParentBagId == null);
                return new TransportHandoverItemDto
                {
                    SessionId = s.SessionId,
                    DonorName = s.Appointment?.Donor?.FullName ?? string.Empty,
                    BagBarcode = bag?.Barcode ?? string.Empty,
                    BloodGroup = bag != null ? BloodBagLabel.GroupLabel(bag.BloodType, bag.RhFactor) : string.Empty,
                    VolumeMl = bag?.VolumeMl ?? s.ActualVolumeMl ?? 0,
                    BagLotNumber = bag?.BagLotNumber,
                    CompletedAt = s.CompletedAt
                };
            })
            .OrderBy(i => i.BagBarcode)
            .ToList();

        return new TransportHandoverDto
        {
            TransportHandoverId = r.TransportHandoverId,
            HandoverCode = r.HandoverCode,
            CampaignId = r.CampaignId,
            CampaignName = r.Campaign?.CampaignName,
            BoxCode = r.BoxCode,
            TemperatureMode = r.TemperatureMode,
            DispatchedTemperatureCelsius = r.DispatchedTemperatureCelsius,
            Status = r.Status,
            DispatchedBy = r.DispatchedBy,
            DispatchedByName = r.DispatchedByUser?.FullName,
            DispatchedAt = r.DispatchedAt,
            ReceivedBy = r.ReceivedBy,
            ReceivedByName = r.ReceivedByUser?.FullName,
            ReceivedAt = r.ReceivedAt,
            ReceivedTemperatureCelsius = r.ReceivedTemperatureCelsius,
            Notes = r.Notes,
            TotalBags = items.Count,
            TotalVolumeMl = items.Sum(i => i.VolumeMl),
            Items = items
        };
    }
}
