using System.Text.Json;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Clinical.DTOs.Common;
using HuyetMach175.Modules.Clinical.DTOs.Patients;
using HuyetMach175.Modules.Clinical.Processing;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Clinical.Services;

public class PatientsService : IPatientsService
{
    private readonly ApplicationDbContext _context;

    public PatientsService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<PatientDto>> GetPatientsAsync(PatientFilterDto filter)
    {
        BloodRequestProcessing.ValidatePagination(filter.PageNumber, filter.PageSize);

        var query = _context.Patients.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(p =>
                EF.Functions.ILike(p.PatientCode, $"%{kw}%") ||
                EF.Functions.ILike(p.FullName, $"%{kw}%") ||
                (p.HistoryNotes != null && EF.Functions.ILike(p.HistoryNotes, $"%{kw}%")));
        }

        var totalCount = await query.CountAsync();
        var today = DateOnly.FromDateTime(VietnamClock.ConvertUtcToVietnam(DateTime.UtcNow));

        var items = await query
            .OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
            .ThenBy(p => p.FullName)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        return new PagedResult<PatientDto>
        {
            Items = items.Select(p => ToDto(p, today)).ToList(),
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<PatientDto> GetPatientByIdAsync(Guid patientId)
    {
        if (patientId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã định danh hồ sơ bệnh nhân không hợp lệ.");
        }

        var patient = await _context.Patients
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.PatientId == patientId);

        if (patient == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy hồ sơ bệnh nhân với mã #{patientId}.");
        }

        var today = DateOnly.FromDateTime(VietnamClock.ConvertUtcToVietnam(DateTime.UtcNow));
        return ToDto(patient, today);
    }

    public async Task<PatientDto> CreatePatientAsync(CreatePatientRequest request, Guid userId, string? ipAddress)
    {
        await BloodRequestProcessing.EnsureActiveUserAsync(_context, userId, "Thông tin người thực hiện không hợp lệ.");

        var patientCode = request.PatientCode?.Trim().ToUpperInvariant() ?? string.Empty;
        var fullName = request.FullName?.Trim() ?? string.Empty;
        var gender = NormalizeGender(request.Gender);
        var historyNotes = string.IsNullOrWhiteSpace(request.HistoryNotes) ? null : request.HistoryNotes.Trim();

        if (string.IsNullOrWhiteSpace(patientCode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã hồ sơ bệnh nhân không được để trống.");
        }

        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Họ tên bệnh nhân không được để trống.");
        }

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(VietnamClock.ConvertUtcToVietnam(now));
        ValidateDateOfBirth(request.DateOfBirth, today);

        var exists = await _context.Patients
            .AsNoTracking()
            .AnyAsync(p => EF.Functions.ILike(p.PatientCode, patientCode));

        if (exists)
        {
            throw new HttpException(StatusCodes.Status409Conflict, $"Mã hồ sơ bệnh nhân '{patientCode}' đã tồn tại trong hệ thống.");
        }

        var entity = new Patient
        {
            PatientCode = patientCode,
            FullName = fullName,
            DateOfBirth = request.DateOfBirth,
            Gender = gender,
            HasIrregularAntibody = request.HasIrregularAntibody,
            HistoryNotes = historyNotes,
            CreatedAt = now
        };

        await using var transaction = await _context.Database.BeginTransactionAsync();

        _context.Patients.Add(entity);
        await _context.SaveChangesAsync();

        _context.AuditLogs.Add(new AuditLog
        {
            TableName = "patients",
            RecordId = entity.PatientId,
            ActionType = ActionType.INSERT,
            OldState = null,
            NewState = JsonSerializer.Serialize(new
            {
                patientId = entity.PatientId,
                patientCode = entity.PatientCode,
                fullName = entity.FullName,
                dateOfBirth = entity.DateOfBirth,
                gender = entity.Gender,
                hasIrregularAntibody = entity.HasIrregularAntibody,
                historyNotes = entity.HistoryNotes
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = $"Tạo hồ sơ bệnh nhân {entity.FullName} ({entity.PatientCode}).",
            CreatedAt = now
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return ToDto(entity, today);
    }

    public async Task<PatientDto> UpdatePatientAsync(Guid patientId, UpdatePatientRequest request, Guid userId, string? ipAddress)
    {
        if (patientId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã định danh hồ sơ bệnh nhân không hợp lệ.");
        }

        await BloodRequestProcessing.EnsureActiveUserAsync(_context, userId, "Thông tin người thực hiện không hợp lệ.");

        var fullName = request.FullName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Họ tên bệnh nhân không được để trống.");
        }

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(VietnamClock.ConvertUtcToVietnam(now));
        ValidateDateOfBirth(request.DateOfBirth, today);

        var gender = NormalizeGender(request.Gender);
        var historyNotes = string.IsNullOrWhiteSpace(request.HistoryNotes) ? null : request.HistoryNotes.Trim();

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var entity = await _context.Patients.FirstOrDefaultAsync(p => p.PatientId == patientId);
        if (entity == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, $"Không tìm thấy hồ sơ bệnh nhân với mã #{patientId}.");
        }

        var oldState = JsonSerializer.Serialize(new
        {
            fullName = entity.FullName,
            dateOfBirth = entity.DateOfBirth,
            gender = entity.Gender,
            hasIrregularAntibody = entity.HasIrregularAntibody,
            historyNotes = entity.HistoryNotes
        });

        entity.FullName = fullName;
        entity.DateOfBirth = request.DateOfBirth;
        entity.Gender = gender;
        entity.HasIrregularAntibody = request.HasIrregularAntibody;
        entity.HistoryNotes = historyNotes;
        entity.UpdatedAt = now;

        _context.AuditLogs.Add(new AuditLog
        {
            TableName = "patients",
            RecordId = entity.PatientId,
            ActionType = ActionType.UPDATE,
            OldState = oldState,
            NewState = JsonSerializer.Serialize(new
            {
                fullName = entity.FullName,
                dateOfBirth = entity.DateOfBirth,
                gender = entity.Gender,
                hasIrregularAntibody = entity.HasIrregularAntibody,
                historyNotes = entity.HistoryNotes
            }),
            PerformedBy = userId,
            IpAddress = ipAddress,
            ChangeReason = $"Cập nhật thông tin hồ sơ bệnh nhân {entity.FullName} ({entity.PatientCode}).",
            CreatedAt = now
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return ToDto(entity, today);
    }

    private static string? NormalizeGender(string? rawGender)
    {
        if (string.IsNullOrWhiteSpace(rawGender))
        {
            return null;
        }

        var trimmed = rawGender.Trim();
        return trimmed.ToLowerInvariant() switch
        {
            "nam" or "male" or "m" => "Nam",
            "nữ" or "nu" or "female" or "f" => "Nữ",
            "khác" or "khac" or "other" => "Khác",
            _ => throw new HttpException(StatusCodes.Status400BadRequest, "Giới tính chỉ chấp nhận: Nam, Nữ hoặc Khác.")
        };
    }

    private static void ValidateDateOfBirth(DateOnly? dob, DateOnly today)
    {
        if (dob.HasValue && dob.Value > today)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Ngày sinh không được lớn hơn ngày hiện tại.");
        }
    }

    public static int? CalculateAge(DateOnly? dob, DateOnly today)
    {
        if (!dob.HasValue) return null;
        var age = today.Year - dob.Value.Year;
        if (dob.Value > today.AddYears(-age))
        {
            age--;
        }
        return Math.Max(0, age);
    }

    private static PatientDto ToDto(Patient p, DateOnly today)
    {
        string? confirmedDisplay = p.ConfirmedBloodType.HasValue && p.ConfirmedRh.HasValue
            ? BloodCompatibilityRules.FormatBloodGroup(p.ConfirmedBloodType.Value, p.ConfirmedRh.Value)
            : null;

        return new PatientDto
        {
            PatientId = p.PatientId,
            PatientCode = p.PatientCode,
            FullName = p.FullName,
            DateOfBirth = p.DateOfBirth,
            Age = CalculateAge(p.DateOfBirth, today),
            Gender = p.Gender,
            ConfirmedBloodType = p.ConfirmedBloodType,
            ConfirmedRh = p.ConfirmedRh,
            ConfirmedBloodGroupDisplay = confirmedDisplay,
            HasIrregularAntibody = p.HasIrregularAntibody,
            HistoryNotes = p.HistoryNotes,
            CreatedAt = p.CreatedAt,
            UpdatedAt = p.UpdatedAt
        };
    }
}
