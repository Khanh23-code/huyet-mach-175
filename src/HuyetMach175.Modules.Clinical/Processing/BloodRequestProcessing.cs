using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Clinical.DTOs.BloodRequests;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Clinical.Processing;

public sealed record ValidatedBloodRequestHeader(
    string PatientCode,
    string PatientName,
    string? PatientGender,
    IssuanceMode IssuanceMode,
    string? PhysicianEmergencyApproval);

public static class BloodRequestProcessing
{
    public static async Task EnsureActiveUserAsync(ApplicationDbContext context, Guid userId, string errorMessage)
    {
        await LoadActiveUserAsync(context, userId, errorMessage);
    }

    public static async Task<User> LoadActiveUserAsync(ApplicationDbContext context, Guid userId, string errorMessage)
    {
        if (userId == Guid.Empty)
        {
            throw new HttpException(StatusCodes.Status401Unauthorized, errorMessage);
        }

        var user = await context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == userId && u.IsActive);

        if (user == null)
        {
            throw new HttpException(StatusCodes.Status401Unauthorized, "Tài khoản thực hiện không tồn tại hoặc đã bị vô hiệu hóa.");
        }

        return user;
    }

    public static void EnsureSameDepartmentAccess(User currentUser, BloodRequest? bloodRequest, string errorMessage)
    {
        if (bloodRequest?.Doctor == null || bloodRequest.Doctor.DepartmentId != currentUser.DepartmentId)
        {
            throw new HttpException(StatusCodes.Status403Forbidden, errorMessage);
        }
    }

    public static void ValidatePagination(int pageNumber, int pageSize)
    {
        if (pageNumber < 1)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Số trang (pageNumber) phải lớn hơn hoặc bằng 1.");
        }

        if (pageSize < 1 || pageSize > 100)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Kích thước trang (pageSize) phải nằm trong khoảng từ 1 đến 100.");
        }
    }

    public static ValidatedBloodRequestHeader ValidateCreateBloodRequest(CreateBloodRequestDto request)
        => ValidateBloodRequestPayload(
            request.PatientCode,
            request.PatientName,
            request.PatientGender,
            request.PatientDateOfBirth,
            request.PatientBloodType,
            request.PatientRh,
            request.UrgencyLevel,
            request.IssuanceMode,
            request.PhysicianEmergencyApproval,
            request.IsDraft,
            request.Items);

    public static ValidatedBloodRequestHeader ValidateUpdateBloodRequest(UpdateBloodRequestDto request)
        => ValidateBloodRequestPayload(
            request.PatientCode,
            request.PatientName,
            request.PatientGender,
            request.PatientDateOfBirth,
            request.PatientBloodType,
            request.PatientRh,
            request.UrgencyLevel,
            request.IssuanceMode,
            request.PhysicianEmergencyApproval,
            isDraft: true,
            request.Items);

    public static void ValidateIssuanceRulesForSubmission(
        BloodType? patientBloodType,
        RhFactor? patientRh,
        UrgencyLevel urgencyLevel,
        IssuanceMode issuanceMode,
        string? physicianEmergencyApproval)
    {
        if (patientBloodType.HasValue != patientRh.HasValue)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Phải chọn đầy đủ cả nhóm máu ABO và yếu tố Rh, hoặc để trống cả hai đối với phiếu tối khẩn chưa rõ nhóm máu.");
        }

        var isBloodGroupUnknown = !patientBloodType.HasValue || !patientRh.HasValue;
        if (isBloodGroupUnknown && urgencyLevel != UrgencyLevel.EMERGENCY)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Chỉ phiếu mức Tối khẩn (Cấp cứu) mới được phép để trống nhóm máu người bệnh.");
        }

        if (isBloodGroupUnknown && issuanceMode != IssuanceMode.EMERGENCY_BYPASS)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Phiếu tối khẩn chưa rõ nhóm máu bắt buộc áp dụng chế độ cấp phát Tối khẩn (cấp ngay - chưa hòa hợp).");
        }

        if (issuanceMode == IssuanceMode.EMERGENCY_BYPASS)
        {
            if (urgencyLevel != UrgencyLevel.EMERGENCY)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Chế độ cấp phát Tối khẩn (cấp ngay - chưa hòa hợp) chỉ áp dụng cho phiếu mức Cấp cứu.");
            }

            if (string.IsNullOrWhiteSpace(physicianEmergencyApproval) || physicianEmergencyApproval.Trim().Length < 3)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Bắt buộc nhập tên/xác nhận bác sĩ chịu trách nhiệm khi chọn chế độ cấp máu Tối khẩn chưa hòa hợp.");
            }
        }
        else if (issuanceMode == IssuanceMode.URGENT_PENDING_AHG && urgencyLevel == UrgencyLevel.ROUTINE)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Phiếu Kế hoạch (thường quy) bắt buộc thực hiện hòa hợp đầy đủ 3 môi trường.");
        }
    }

    private static ValidatedBloodRequestHeader ValidateBloodRequestPayload(
        string? rawPatientCode,
        string? rawPatientName,
        string? rawPatientGender,
        DateOnly? patientDateOfBirth,
        BloodType? patientBloodType,
        RhFactor? patientRh,
        UrgencyLevel urgencyLevel,
        IssuanceMode? requestedIssuanceMode,
        string? rawPhysicianEmergencyApproval,
        bool isDraft,
        List<CreateBloodRequestItemDto>? items)
    {
        var patientCode = rawPatientCode?.Trim() ?? string.Empty;
        var patientName = rawPatientName?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(patientCode))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Mã người bệnh (patientCode) không được để trống.");
        }

        if (string.IsNullOrWhiteSpace(patientName))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Tên người bệnh (patientName) không được để trống.");
        }

        string? normalizedGender = null;
        if (!string.IsNullOrWhiteSpace(rawPatientGender))
        {
            normalizedGender = rawPatientGender.Trim().ToLowerInvariant() switch
            {
                "nam" or "male" or "m" => "Nam",
                "nữ" or "nu" or "female" or "f" => "Nữ",
                "khác" or "khac" or "other" => "Khác",
                _ => throw new HttpException(StatusCodes.Status400BadRequest, "Giới tính người bệnh chỉ chấp nhận: Nam, Nữ hoặc Khác.")
            };
        }

        var today = DateOnly.FromDateTime(VietnamClock.ConvertUtcToVietnam(DateTime.UtcNow));
        if (patientDateOfBirth.HasValue && patientDateOfBirth.Value > today)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Ngày sinh người bệnh không được lớn hơn ngày hiện tại.");
        }

        if (patientBloodType.HasValue != patientRh.HasValue)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Phải chọn đầy đủ cả nhóm máu ABO và yếu tố Rh, hoặc để trống cả hai đối với phiếu tối khẩn chưa rõ nhóm máu.");
        }

        var isBloodGroupUnknown = !patientBloodType.HasValue || !patientRh.HasValue;
        var resolvedIssuanceMode = requestedIssuanceMode
            ?? (isBloodGroupUnknown && urgencyLevel == UrgencyLevel.EMERGENCY
                ? IssuanceMode.EMERGENCY_BYPASS
                : IssuanceMode.FULL_CROSSMATCH);

        var approvalTrimmed = string.IsNullOrWhiteSpace(rawPhysicianEmergencyApproval)
            ? null
            : rawPhysicianEmergencyApproval.Trim();

        if (!isDraft)
        {
            ValidateIssuanceRulesForSubmission(
                patientBloodType,
                patientRh,
                urgencyLevel,
                resolvedIssuanceMode,
                approvalTrimmed);
        }
        else
        {
            if (isBloodGroupUnknown && urgencyLevel != UrgencyLevel.EMERGENCY)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Chỉ phiếu mức Tối khẩn (Cấp cứu) mới được phép để trống nhóm máu người bệnh.");
            }
            if (resolvedIssuanceMode == IssuanceMode.EMERGENCY_BYPASS && urgencyLevel != UrgencyLevel.EMERGENCY)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Chế độ cấp phát Tối khẩn (cấp ngay - chưa hòa hợp) chỉ áp dụng cho phiếu mức Cấp cứu.");
            }
            if (resolvedIssuanceMode == IssuanceMode.URGENT_PENDING_AHG && urgencyLevel == UrgencyLevel.ROUTINE)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Phiếu Kế hoạch (thường quy) bắt buộc thực hiện hòa hợp đầy đủ 3 môi trường.");
            }
        }

        if (items == null || items.Count == 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Phiếu yêu cầu máu phải có ít nhất 1 loại chế phẩm.");
        }

        var duplicateComponentIds = items
            .GroupBy(i => i.ComponentTypeId)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicateComponentIds.Count > 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Không được chọn trùng loại chế phẩm máu trong cùng một phiếu yêu cầu.");
        }

        foreach (var item in items)
        {
            if (item.RequestedVolumeMl > 0)
            {
                if (item.RequestedVolumeMl < BloodVolumeAllocationPolicy.MinRequestedVolumeMl ||
                    item.RequestedVolumeMl > BloodVolumeAllocationPolicy.MaxRequestedVolumeMl)
                {
                    throw new HttpException(
                        StatusCodes.Status400BadRequest,
                        $"Thể tích yêu cầu cho mỗi chế phẩm phải từ {BloodVolumeAllocationPolicy.MinRequestedVolumeMl} ml đến {BloodVolumeAllocationPolicy.MaxRequestedVolumeMl} ml.");
                }
            }
            else if (item.RequestedUnits <= 0 || item.RequestedUnits > 100)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Vui lòng nhập thể tích yêu cầu hợp lệ ({BloodVolumeAllocationPolicy.MinRequestedVolumeMl}–{BloodVolumeAllocationPolicy.MaxRequestedVolumeMl} ml) cho mỗi chế phẩm.");
            }
        }

        return new ValidatedBloodRequestHeader(
            patientCode,
            patientName,
            normalizedGender,
            resolvedIssuanceMode,
            approvalTrimmed);
    }

    public static async Task<bool> HasHospitalWideClinicalAccessAsync(
        ApplicationDbContext context,
        Guid userId,
        params string[] permissionCodes)
    {
        if (permissionCodes.Length == 0)
        {
            return false;
        }

        return await context.Users
            .AsNoTracking()
            .Where(u => u.UserId == userId && u.IsActive)
            .SelectMany(u => u.UserRoles)
            .Where(ur => ur.Role != null && ur.Role.IsActive)
            .SelectMany(ur => ur.Role!.RolePermissions)
            .AnyAsync(rp =>
                rp.Permission != null &&
                permissionCodes.Contains(rp.Permission.PermissionCode));
    }

    public static async Task<string> GenerateRequestCodeAsync(ApplicationDbContext context, DateTime nowUtc)
    {
        var localDate = VietnamClock.ConvertUtcToVietnam(nowUtc);
        var prefix = $"YC-{localDate:yyMMdd}-";

        var countToday = await context.BloodRequests
            .CountAsync(r => r.RequestCode.StartsWith(prefix));
        var seq = countToday + 1;
        var requestCode = $"{prefix}{seq:D3}";

        while (await context.BloodRequests.AnyAsync(r => r.RequestCode == requestCode))
        {
            seq++;
            requestCode = $"{prefix}{seq:D3}";
        }

        return requestCode;
    }

    public static async Task<string> GenerateHandoverSessionCodeAsync(ApplicationDbContext context, DateTime nowUtc)
    {
        var localDate = VietnamClock.ConvertUtcToVietnam(nowUtc);
        var prefix = $"LOT-HO-{localDate:yyyyMMdd}-";

        var existingCodes = await context.BloodHandoverSessions
            .Where(s => s.SessionCode.StartsWith(prefix))
            .Select(s => s.SessionCode)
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
        var sessionCode = $"{prefix}{seq:D4}";

        while (await context.BloodHandoverSessions.AnyAsync(s => s.SessionCode == sessionCode))
        {
            seq++;
            sessionCode = $"{prefix}{seq:D4}";
        }

        return sessionCode;
    }
}
