using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.BagLots;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Donation.Services;

public class BagLotsService : IBagLotsService
{
    public const int CpdWholeBloodLifeDays = 21;
    public const int Cpda1WholeBloodLifeDays = 35;

    private readonly ApplicationDbContext _context;
    private readonly IAuditContextAccessor? _auditContext;

    public BagLotsService(ApplicationDbContext context, IAuditContextAccessor? auditContext = null)
    {
        _context = context;
        _auditContext = auditContext;
    }

    public static int ResolveWholeBloodLifeDays(AnticoagulantType anticoagulantType, int fallbackLifeDays = Cpda1WholeBloodLifeDays) =>
        anticoagulantType switch
        {
            AnticoagulantType.CPD => CpdWholeBloodLifeDays,
            AnticoagulantType.CPDA_1 => Cpda1WholeBloodLifeDays,
            AnticoagulantType.CPD_SAGM => Cpda1WholeBloodLifeDays,
            _ => fallbackLifeDays
        };

    public async Task<List<BagLotDto>> GetBagLotsAsync(bool? activeOnly, bool includeExpired, string? search)
    {
        var today = VietnamClock.CurrentVietnamToday();
        var query = _context.BagLots.AsNoTracking();

        if (activeOnly == true)
        {
            query = query.Where(l => l.IsActive);
        }

        if (!includeExpired)
        {
            query = query.Where(l => l.ExpiryDate >= today);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim();
            query = query.Where(l =>
                EF.Functions.ILike(l.LotNumber, $"%{kw}%") ||
                EF.Functions.ILike(l.Manufacturer, $"%{kw}%"));
        }

        var items = await query
            .OrderByDescending(l => l.IsActive)
            .ThenBy(l => l.ExpiryDate)
            .ThenBy(l => l.LotNumber)
            .Select(l => new BagLotDto
            {
                BagLotId = l.BagLotId,
                LotNumber = l.LotNumber,
                BagType = l.BagType,
                AnticoagulantType = l.AnticoagulantType,
                WholeBloodLifeDays = l.AnticoagulantType == AnticoagulantType.CPD
                    ? CpdWholeBloodLifeDays
                    : Cpda1WholeBloodLifeDays,
                ExpiryDate = l.ExpiryDate,
                IsExpired = l.ExpiryDate < today,
                Manufacturer = l.Manufacturer,
                Notes = l.Notes,
                IsActive = l.IsActive,
                UsedBagCount = l.BloodBags.Count,
                CreatedAt = l.CreatedAt
            })
            .ToListAsync();

        return items;
    }

    public async Task<BagLotDto> CreateBagLotAsync(CreateBagLotRequest request, Guid userId)
    {
        var lotNumber = request.LotNumber?.Trim() ?? string.Empty;
        var manufacturer = request.Manufacturer?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(lotNumber))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Số lô túi máu không được để trống.");
        }

        if (string.IsNullOrWhiteSpace(manufacturer))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Tên hãng sản xuất không được để trống.");
        }

        var today = VietnamClock.CurrentVietnamToday();
        if (request.ExpiryDate <= today)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Hạn sử dụng lô túi phải lớn hơn ngày hiện tại.");
        }

        var exists = await _context.BagLots
            .AsNoTracking()
            .AnyAsync(l => l.LotNumber.ToLower() == lotNumber.ToLower());

        if (exists)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Số lô túi '{lotNumber}' đã tồn tại trong hệ thống.");
        }

        var now = DateTime.UtcNow;
        var entity = new BagLot
        {
            LotNumber = lotNumber,
            BagType = request.BagType,
            AnticoagulantType = request.AnticoagulantType,
            ExpiryDate = request.ExpiryDate,
            Manufacturer = manufacturer,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            IsActive = true,
            CreatedBy = userId == Guid.Empty ? null : userId,
            CreatedAt = now
        };

        _context.BagLots.Add(entity);
        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "bag_lots",
            entity.BagLotId,
            ActionType.INSERT,
            null,
            new
            {
                lotNumber = entity.LotNumber,
                bagType = entity.BagType.ToString(),
                anticoagulantType = entity.AnticoagulantType.ToString(),
                expiryDate = entity.ExpiryDate,
                manufacturer = entity.Manufacturer
            },
            userId == Guid.Empty ? null : userId,
            $"Khai báo lô túi lấy máu mới '{entity.LotNumber}' ({entity.BagType} - {entity.AnticoagulantType}, HSD: {entity.ExpiryDate:dd/MM/yyyy}).",
            _auditContext?.GetClientIpAddress(),
            now));

        await _context.SaveChangesAsync();

        return new BagLotDto
        {
            BagLotId = entity.BagLotId,
            LotNumber = entity.LotNumber,
            BagType = entity.BagType,
            AnticoagulantType = entity.AnticoagulantType,
            WholeBloodLifeDays = ResolveWholeBloodLifeDays(entity.AnticoagulantType),
            ExpiryDate = entity.ExpiryDate,
            IsExpired = false,
            Manufacturer = entity.Manufacturer,
            Notes = entity.Notes,
            IsActive = entity.IsActive,
            UsedBagCount = 0,
            CreatedAt = entity.CreatedAt
        };
    }

    public async Task<BagLotDto> UpdateBagLotStatusAsync(Guid bagLotId, UpdateBagLotStatusRequest request, Guid userId)
    {
        if (bagLotId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "ID lô túi không hợp lệ.");
        }

        var entity = await _context.BagLots
            .Include(l => l.BloodBags)
            .FirstOrDefaultAsync(l => l.BagLotId == bagLotId);

        if (entity == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy lô túi với ID {bagLotId}.");
        }

        var oldActive = entity.IsActive;
        entity.IsActive = request.IsActive;
        var now = DateTime.UtcNow;

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "bag_lots",
            entity.BagLotId,
            ActionType.STATUS_CHANGE,
            new { isActive = oldActive },
            new { isActive = entity.IsActive, lotNumber = entity.LotNumber },
            userId == Guid.Empty ? null : userId,
            entity.IsActive
                ? $"Kích hoạt lại lô túi '{entity.LotNumber}'."
                : $"Tạm ngưng sử dụng lô túi '{entity.LotNumber}'.",
            _auditContext?.GetClientIpAddress(),
            now));

        await _context.SaveChangesAsync();

        var today = VietnamClock.CurrentVietnamToday();
        return new BagLotDto
        {
            BagLotId = entity.BagLotId,
            LotNumber = entity.LotNumber,
            BagType = entity.BagType,
            AnticoagulantType = entity.AnticoagulantType,
            WholeBloodLifeDays = ResolveWholeBloodLifeDays(entity.AnticoagulantType),
            ExpiryDate = entity.ExpiryDate,
            IsExpired = entity.ExpiryDate < today,
            Manufacturer = entity.Manufacturer,
            Notes = entity.Notes,
            IsActive = entity.IsActive,
            UsedBagCount = entity.BloodBags.Count,
            CreatedAt = entity.CreatedAt
        };
    }
}
