using System.Text;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Audit.DTOs;
using HuyetMach175.SharedKernel.Common;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Audit.Services;

public interface IAuditLogsService
{
    Task<AuditPagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogFilterDto filter);
    Task<AuditPagedResult<BagStatusAuditLogDto>> GetBagStatusLogsAsync(BagStatusLogFilterDto filter);
    Task<List<string>> GetDistinctTableNamesAsync();
    Task<byte[]> ExportAuditLogsCsvAsync(AuditLogFilterDto filter);
}

public class AuditLogsService : IAuditLogsService
{
    private const int MaxExportRows = 10_000;
    private readonly ApplicationDbContext _context;

    public AuditLogsService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<AuditPagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogFilterDto filter)
    {
        var pageNumber = filter.PageNumber > 0 ? filter.PageNumber : 1;
        var pageSize = filter.PageSize > 0 ? Math.Min(filter.PageSize, 100) : 20;

        var query = ApplyAuditFilter(_context.AuditLogs.AsNoTracking(), filter);

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(l => l.CreatedAt)
            .ThenByDescending(l => l.LogId)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new AuditLogDto
            {
                LogId = l.LogId,
                TableName = l.TableName,
                RecordId = l.RecordId,
                ActionType = l.ActionType.ToString(),
                OldState = l.OldState,
                NewState = l.NewState,
                PerformedBy = l.PerformedBy,
                PerformedByName = l.PerformedByUser != null ? l.PerformedByUser.FullName : null,
                PerformedByUsername = l.PerformedByUser != null ? l.PerformedByUser.Username : null,
                IpAddress = l.IpAddress,
                ChangeReason = l.ChangeReason,
                CorrelationId = l.CorrelationId,
                CreatedAt = l.CreatedAt
            })
            .ToListAsync();

        return new AuditPagedResult<AuditLogDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize
        };
    }

    public async Task<AuditPagedResult<BagStatusAuditLogDto>> GetBagStatusLogsAsync(BagStatusLogFilterDto filter)
    {
        var pageNumber = filter.PageNumber > 0 ? filter.PageNumber : 1;
        var pageSize = filter.PageSize > 0 ? Math.Min(filter.PageSize, 100) : 20;

        var query = _context.BloodBagStatusLogs.AsNoTracking();

        if (filter.BagId.HasValue)
        {
            query = query.Where(l => l.BagId == filter.BagId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Barcode))
        {
            var bc = filter.Barcode.Trim();
            query = query.Where(l => l.BloodBag != null && EF.Functions.ILike(l.BloodBag.Barcode, $"%{bc}%"));
        }

        if (filter.FromStatus.HasValue)
        {
            query = query.Where(l => l.FromStatus == filter.FromStatus.Value);
        }

        if (filter.ToStatus.HasValue)
        {
            query = query.Where(l => l.ToStatus == filter.ToStatus.Value);
        }

        if (filter.PerformedBy.HasValue)
        {
            query = query.Where(l => l.PerformedById == filter.PerformedBy.Value);
        }

        if (filter.FromDate.HasValue)
        {
            var fromUtc = NormalizeUtc(filter.FromDate.Value);
            query = query.Where(l => l.CreatedAt >= fromUtc);
        }

        if (filter.ToDate.HasValue)
        {
            var toUtc = NormalizeUtc(filter.ToDate.Value);
            query = query.Where(l => l.CreatedAt <= toUtc);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(l =>
                (l.BloodBag != null && EF.Functions.ILike(l.BloodBag.Barcode, $"%{kw}%")) ||
                (l.Notes != null && EF.Functions.ILike(l.Notes, $"%{kw}%")) ||
                (l.ReasonCode != null && EF.Functions.ILike(l.ReasonCode, $"%{kw}%")) ||
                (l.PerformedByUser != null && (
                    EF.Functions.ILike(l.PerformedByUser.FullName, $"%{kw}%") ||
                    EF.Functions.ILike(l.PerformedByUser.Username, $"%{kw}%"))));
        }

        var totalCount = await query.CountAsync();
        var rows = await query
            .OrderByDescending(l => l.CreatedAt)
            .ThenByDescending(l => l.LogId)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new
            {
                l.LogId,
                l.BagId,
                Barcode = l.BloodBag != null ? l.BloodBag.Barcode : string.Empty,
                BloodType = l.BloodBag != null ? (BloodType?)l.BloodBag.BloodType : null,
                RhFactor = l.BloodBag != null ? (RhFactor?)l.BloodBag.RhFactor : null,
                l.FromStatus,
                l.ToStatus,
                l.PerformedById,
                PerformedByName = l.PerformedByUser != null ? l.PerformedByUser.FullName : null,
                l.AuditLogId,
                l.Notes,
                l.ReasonCode,
                l.Temperature,
                l.CreatedAt
            })
            .ToListAsync();

        var items = rows.Select(r => new BagStatusAuditLogDto
        {
            LogId = r.LogId,
            BagId = r.BagId,
            Barcode = r.Barcode,
            BloodGroup = r.BloodType.HasValue && r.RhFactor.HasValue
                ? $"{r.BloodType.Value}{(r.RhFactor.Value == RhFactor.POSITIVE ? "+" : "-")}"
                : string.Empty,
            FromStatus = r.FromStatus.ToString(),
            ToStatus = r.ToStatus.ToString(),
            PerformedById = r.PerformedById,
            PerformedByName = r.PerformedByName,
            AuditLogId = r.AuditLogId,
            Notes = r.Notes,
            ReasonCode = r.ReasonCode,
            Temperature = r.Temperature,
            CreatedAt = r.CreatedAt
        }).ToList();

        return new AuditPagedResult<BagStatusAuditLogDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize
        };
    }

    public async Task<List<string>> GetDistinctTableNamesAsync()
    {
        return await _context.AuditLogs
            .AsNoTracking()
            .Select(l => l.TableName)
            .Distinct()
            .OrderBy(t => t)
            .ToListAsync();
    }

    public async Task<byte[]> ExportAuditLogsCsvAsync(AuditLogFilterDto filter)
    {
        var query = ApplyAuditFilter(_context.AuditLogs.AsNoTracking(), filter);
        var rows = await query
            .OrderByDescending(l => l.CreatedAt)
            .ThenByDescending(l => l.LogId)
            .Take(MaxExportRows)
            .Select(l => new
            {
                l.LogId,
                l.CreatedAt,
                l.TableName,
                l.RecordId,
                ActionType = l.ActionType.ToString(),
                PerformedByName = l.PerformedByUser != null ? l.PerformedByUser.FullName : "Hệ thống",
                PerformedByUsername = l.PerformedByUser != null ? l.PerformedByUser.Username : string.Empty,
                l.IpAddress,
                l.CorrelationId,
                l.ChangeReason,
                l.OldState,
                l.NewState
            })
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("LogId,ThoiGianVN,BangDuLieu,RecordId,HanhDong,NguoiThucHien,Username,IpAddress,CorrelationId,LyDo,TrangThaiCu,TrangThaiMoi");

        foreach (var r in rows)
        {
            var vnTime = VietnamClock.ConvertUtcToVietnam(r.CreatedAt).ToString("dd/MM/yyyy HH:mm:ss");
            sb.Append(Csv(r.LogId.ToString())).Append(',')
              .Append(Csv(vnTime)).Append(',')
              .Append(Csv(r.TableName)).Append(',')
              .Append(Csv(r.RecordId.ToString())).Append(',')
              .Append(Csv(r.ActionType)).Append(',')
              .Append(Csv(r.PerformedByName)).Append(',')
              .Append(Csv(r.PerformedByUsername)).Append(',')
              .Append(Csv(r.IpAddress)).Append(',')
              .Append(Csv(r.CorrelationId)).Append(',')
              .Append(Csv(r.ChangeReason)).Append(',')
              .Append(Csv(r.OldState)).Append(',')
              .Append(Csv(r.NewState)).AppendLine();
        }

        // UTF-8 BOM để Excel mở tiếng Việt chuẩn không lỗi font.
        var bom = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var result = new byte[bom.Length + body.Length];
        Buffer.BlockCopy(bom, 0, result, 0, bom.Length);
        Buffer.BlockCopy(body, 0, result, bom.Length, body.Length);
        return result;
    }

    private static IQueryable<HuyetMach175.Api.Data.Entities.AuditLog> ApplyAuditFilter(
        IQueryable<HuyetMach175.Api.Data.Entities.AuditLog> query,
        AuditLogFilterDto filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.TableName))
        {
            var tbl = filter.TableName.Trim();
            query = query.Where(l => l.TableName == tbl);
        }

        if (filter.ActionType.HasValue)
        {
            query = query.Where(l => l.ActionType == filter.ActionType.Value);
        }

        if (filter.PerformedBy.HasValue)
        {
            query = query.Where(l => l.PerformedBy == filter.PerformedBy.Value);
        }

        if (filter.RecordId.HasValue)
        {
            query = query.Where(l => l.RecordId == filter.RecordId.Value);
        }

        if (filter.FromDate.HasValue)
        {
            var fromUtc = NormalizeUtc(filter.FromDate.Value);
            query = query.Where(l => l.CreatedAt >= fromUtc);
        }

        if (filter.ToDate.HasValue)
        {
            var toUtc = NormalizeUtc(filter.ToDate.Value);
            query = query.Where(l => l.CreatedAt <= toUtc);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(l =>
                EF.Functions.ILike(l.TableName, $"%{kw}%") ||
                (l.ChangeReason != null && EF.Functions.ILike(l.ChangeReason, $"%{kw}%")) ||
                (l.CorrelationId != null && EF.Functions.ILike(l.CorrelationId, $"%{kw}%")) ||
                (l.IpAddress != null && EF.Functions.ILike(l.IpAddress, $"%{kw}%")) ||
                (l.PerformedByUser != null && (
                    EF.Functions.ILike(l.PerformedByUser.FullName, $"%{kw}%") ||
                    EF.Functions.ILike(l.PerformedByUser.Username, $"%{kw}%"))));
        }

        return query;
    }

    private static DateTime NormalizeUtc(DateTime dt) => dt.Kind switch
    {
        DateTimeKind.Utc => dt,
        DateTimeKind.Local => dt.ToUniversalTime(),
        _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
    };

    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var escaped = value.Replace("\"", "\"\"");
        return $"\"{escaped}\"";
    }
}
