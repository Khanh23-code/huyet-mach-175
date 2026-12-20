using System.Security.Cryptography;
using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Auth.DTOs.Common;
using HuyetMach175.Modules.Auth.DTOs.Users;
using HuyetMach175.Modules.Auth.Mappings;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using HuyetMach175.SharedKernel.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HuyetMach175.Modules.Auth.Services;

public class UsersService : IUsersService
{
    private readonly ApplicationDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IMemoryCache _cache;
    private readonly IAuditContextAccessor? _auditContext;

    public UsersService(
        ApplicationDbContext context,
        IPasswordHasher passwordHasher,
        IMemoryCache cache,
        IAuditContextAccessor? auditContext = null)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _cache = cache;
        _auditContext = auditContext;
    }

    public async Task<PagedResult<UserListItemDto>> GetUsersAsync(UserFilterDto filter)
    {
        var query = _context.Users
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.KeyWord))
        {
            var kw = filter.KeyWord.Trim().ToLower();
            query = query.Where(u =>
                u.Username.ToLower().Contains(kw) ||
                u.FullName.ToLower().Contains(kw) ||
                u.StaffCode.ToLower().Contains(kw) ||
                (u.Email != null && u.Email.ToLower().Contains(kw)) ||
                (u.PhoneNumber != null && u.PhoneNumber.Contains(kw)));
        }

        if (filter.DepartmentId.HasValue)
        {
            query = query.Where(u => u.DepartmentId == filter.DepartmentId.Value);
        }

        var targetRoles = new List<string>();
        if (filter.RoleCodes != null && filter.RoleCodes.Count > 0)
        {
            foreach (var rc in filter.RoleCodes)
            {
                if (!string.IsNullOrWhiteSpace(rc))
                {
                    var parts = rc.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    foreach (var part in parts)
                    {
                        if (!targetRoles.Contains(part, StringComparer.OrdinalIgnoreCase))
                            targetRoles.Add(part.ToUpperInvariant());
                    }
                }
            }
        }
        if (!string.IsNullOrWhiteSpace(filter.RoleCode))
        {
            var parts = filter.RoleCode.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var part in parts)
            {
                if (!targetRoles.Contains(part, StringComparer.OrdinalIgnoreCase))
                    targetRoles.Add(part.ToUpperInvariant());
            }
        }
        if (targetRoles.Count > 0)
        {
            query = query.Where(u => u.UserRoles.Any(ur => ur.Role != null && targetRoles.Contains(ur.Role.RoleCode)));
        }

        if (filter.IsActive.HasValue)
        {
            query = query.Where(u => u.IsActive == filter.IsActive.Value);
        }

        var totalCount = await query.CountAsync();

        var users = await query
            .OrderBy(u => u.StaffCode)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(UserMappings.ProjectToListItem)
            .ToListAsync();

        return new PagedResult<UserListItemDto>
        {
            Items = users,
            TotalCount = totalCount,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize
        };
    }

    public async Task<UserListItemDto> GetUserByIdAsync(Guid userId)
    {
        var user = await _context.Users
            .AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(UserMappings.ProjectToListItem)
            .FirstOrDefaultAsync();

        if (user == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy người dùng trong hệ thống.");
        }

        return user;
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task EnsureUniqueAsync(
        string username, string staffCode, string? email, string? phone, Guid? excludeUserId = null)
    {
        var errors = new Dictionary<string, string>();

        var others = _context.Users.AsNoTracking()
            .Where(u => excludeUserId == null || u.UserId != excludeUserId);

        if (await others.AnyAsync(u => u.Username == username))
            errors["username"] = "Tên đăng nhập đã được sử dụng";

        if (await others.AnyAsync(u => u.StaffCode == staffCode))
            errors["staffCode"] = "Mã nhân viên đã tồn tại";

        if (email != null && await others.AnyAsync(u => u.Email != null && u.Email.ToLower() == email))
            errors["email"] = "Email đã được sử dụng";

        if (phone != null && await others.AnyAsync(u => u.PhoneNumber == phone))
            errors["phoneNumber"] = "Số điện thoại đã được sử dụng";

        if (errors.Count > 0)
            throw new HttpException(StatusCodes.Status409Conflict, "Dữ liệu bị trùng với người dùng khác", errors);
    }

    public async Task<UserListItemDto> CreateUserAsync(CreateUserRequest request, bool isSysAdmin = true)
    {
        if (request == null)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Dữ liệu gửi lên không hợp lệ.");
        }

        string username = request.Username.Trim();
        string staffCode = request.StaffCode.Trim().ToUpperInvariant();
        string? email = NormalizeOptional(request.Email)?.ToLowerInvariant();
        string? phone = NormalizeOptional(request.PhoneNumber);

        await EnsureUniqueAsync(username, staffCode, email, phone);

        if (!await _context.Departments.AnyAsync(d => d.DepartmentId == request.DepartmentId))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Khoa/phòng không tồn tại.",
                new Dictionary<string, string> { ["departmentId"] = "Khoa/phòng không tồn tại" });
        }

        var requestedRoleIds = request.RoleIds.Distinct().ToList();
        var targetRoles = await _context.Roles
            .Where(r => requestedRoleIds.Contains(r.RoleId))
            .ToListAsync();

        if (targetRoles.Count != requestedRoleIds.Count)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Có vai trò không hợp lệ.",
                new Dictionary<string, string> { ["roleIds"] = "Có vai trò không hợp lệ" });
        }

        if (targetRoles.Any(r => !r.IsActive))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Không thể gán vai trò đã bị vô hiệu hóa.",
                new Dictionary<string, string> { ["roleIds"] = "Có vai trò đã bị vô hiệu hóa" });
        }

        if (!isSysAdmin && targetRoles.Any(r => r.RoleCode == "SYS"))
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Chỉ quản trị hệ thống (SYS) mới được gán vai trò SYS.");
        }

        var user = new User
        {
            DepartmentId = request.DepartmentId,
            Username = username,
            StaffCode = staffCode,
            FullName = request.FullName.Trim(),
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            Email = email,
            PhoneNumber = phone,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var role in targetRoles)
        {
            user.UserRoles.Add(new UserRole
            {
                RoleId = role.RoleId,
                CreatedAt = DateTime.UtcNow
            });
        }

        _context.Users.Add(user);
        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "users",
            user.UserId,
            ActionType.INSERT,
            null,
            new
            {
                username = user.Username,
                staffCode = user.StaffCode,
                fullName = user.FullName,
                departmentId = user.DepartmentId,
                roles = targetRoles.Select(r => r.RoleCode).ToList(),
                isActive = user.IsActive
            },
            _auditContext?.GetCurrentUserId(),
            $"Tạo mới tài khoản '{user.Username}' ({user.StaffCode}) với vai trò: {string.Join(", ", targetRoles.Select(r => r.RoleCode))}.",
            _auditContext?.GetClientIpAddress(),
            user.CreatedAt));
        await _context.SaveChangesAsync();

        return await GetUserByIdAsync(user.UserId);
    }

    public async Task<UserListItemDto> UpdateUserAsync(Guid userId, UpdateUserRequest request, bool isSysAdmin = true)
    {
        var user = await _context.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.UserId == userId);

        if (user == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy người dùng.");
        }

        if (!isSysAdmin && user.UserRoles.Any(ur => ur.Role != null && string.Equals(ur.Role.RoleCode, "SYS", StringComparison.OrdinalIgnoreCase)))
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Chỉ quản trị hệ thống (SYS) mới có quyền chỉnh sửa tài khoản SYS.");
        }

        if (!await _context.Departments.AnyAsync(d => d.DepartmentId == request.DepartmentId))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Khoa/phòng không tồn tại.",
                new Dictionary<string, string> { ["departmentId"] = "Khoa/phòng không tồn tại" });
        }

        string? email = NormalizeOptional(request.Email)?.ToLowerInvariant();
        string? phone = NormalizeOptional(request.PhoneNumber);

        await EnsureUniqueAsync(user.Username, user.StaffCode, email, phone, excludeUserId: userId);

        var oldUserState = new
        {
            fullName = user.FullName,
            email = user.Email,
            phoneNumber = user.PhoneNumber,
            departmentId = user.DepartmentId
        };

        user.FullName = request.FullName.Trim();
        user.Email = email;
        user.PhoneNumber = phone;
        user.DepartmentId = request.DepartmentId;

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "users",
            user.UserId,
            ActionType.UPDATE,
            oldUserState,
            new
            {
                fullName = user.FullName,
                email = user.Email,
                phoneNumber = user.PhoneNumber,
                departmentId = user.DepartmentId
            },
            _auditContext?.GetCurrentUserId(),
            $"Cập nhật thông tin tài khoản '{user.Username}'.",
            _auditContext?.GetClientIpAddress()));
        await _context.SaveChangesAsync();

        return await GetUserByIdAsync(userId);
    }

    public async Task<UserListItemDto> UpdateUserStatusAsync(
        Guid userId,
        UpdateUserStatusRequest request,
        Guid? currentUserId = null,
        bool isSysAdmin = true)
    {
        var user = await _context.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.UserId == userId);

        if (user == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Mã người dùng này không tồn tại.");
        }

        if (currentUserId.HasValue && currentUserId.Value == userId && !request.IsActive)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Không thể tự khóa tài khoản của chính mình.");
        }

        bool targetIsSys = user.UserRoles.Any(ur =>
            ur.Role != null && string.Equals(ur.Role.RoleCode, "SYS", StringComparison.OrdinalIgnoreCase));

        if (!isSysAdmin && targetIsSys)
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Chỉ quản trị hệ thống (SYS) mới có quyền khóa hoặc mở khóa tài khoản SYS.");
        }

        if (!request.IsActive && targetIsSys)
        {
            var hasOtherActiveSys = await _context.Users.AnyAsync(u =>
                u.UserId != userId &&
                u.IsActive &&
                u.UserRoles.Any(ur => ur.Role != null && ur.Role.IsActive && ur.Role.RoleCode == "SYS"));

            if (!hasOtherActiveSys)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Không thể khóa tài khoản quản trị hệ thống (SYS) hoạt động cuối cùng.");
            }
        }

        var oldIsActive = user.IsActive;
        var revokedCount = 0;
        user.IsActive = request.IsActive;

        if (request.IsActive == false)
        {
            var activeTokens = await _context.RefreshTokens
                .Where(rt => !rt.IsRevoked && rt.UserId == userId)
                .ToListAsync();

            foreach (var token in activeTokens)
            {
                token.IsRevoked = true;
            }
            revokedCount = activeTokens.Count;
        }

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "users",
            user.UserId,
            ActionType.STATUS_CHANGE,
            new { isActive = oldIsActive },
            new { isActive = user.IsActive, revokedTokenCount = revokedCount },
            currentUserId ?? _auditContext?.GetCurrentUserId(),
            user.IsActive
                ? $"Mở khóa tài khoản '{user.Username}'."
                : $"Khóa tài khoản '{user.Username}' (thu hồi {revokedCount} phiên đăng nhập).",
            _auditContext?.GetClientIpAddress()));

        await _context.SaveChangesAsync();
        _cache.Remove(PermissionAuthorizationHandler.CacheKey(userId)); // khoá/mở khoá có hiệu lực ngay

        return await GetUserByIdAsync(userId);
    }

    public async Task<UserListItemDto> UpdateUserRolesAsync(Guid userId, UpdateUserRolesRequest request, bool isSysAdmin = true)
    {
        var user = await _context.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.UserId == userId);

        if (user == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy người dùng trong hệ thống.");
        }

        bool currentlySys = user.UserRoles.Any(ur => ur.Role != null && ur.Role.RoleCode == "SYS");

        if (!isSysAdmin && currentlySys)
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Chỉ quản trị hệ thống (SYS) mới có quyền chỉnh sửa vai trò của người dùng có vai trò SYS.");
        }

        if (request.UserRoles == null || request.UserRoles.Count == 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Người dùng phải có ít nhất một vai trò.");
        }

        var requestedRoleIds = request.UserRoles.Distinct().ToList();
        var targetRoles = await _context.Roles
            .Where(r => requestedRoleIds.Contains(r.RoleId))
            .ToListAsync();

        if (targetRoles.Count != requestedRoleIds.Count)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Một hoặc nhiều mã vai trò không hợp lệ.");
        }

        if (targetRoles.Any(r => !r.IsActive))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Không thể gán vai trò đã bị vô hiệu hóa.",
                new Dictionary<string, string> { ["userRoles"] = "Có vai trò đã bị vô hiệu hóa" });
        }

        if (!isSysAdmin && targetRoles.Any(r => r.RoleCode == "SYS"))
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Chỉ quản trị hệ thống (SYS) mới được phép gán vai trò SYS.");
        }

        if (currentlySys && user.IsActive && targetRoles.All(r => r.RoleCode != "SYS"))
        {
            var hasOtherActiveSys = await _context.Users.AnyAsync(u =>
                u.UserId != userId &&
                u.IsActive &&
                u.UserRoles.Any(ur => ur.Role != null && ur.Role.IsActive && ur.Role.RoleCode == "SYS"));

            if (!hasOtherActiveSys)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Không thể gỡ vai trò SYS của tài khoản quản trị hệ thống hoạt động cuối cùng.");
            }
        }

        var oldRoleCodes = user.UserRoles
            .Where(ur => ur.Role != null)
            .Select(ur => ur.Role!.RoleCode)
            .OrderBy(c => c)
            .ToList();
        var newRoleCodes = targetRoles
            .Select(r => r.RoleCode)
            .OrderBy(c => c)
            .ToList();

        var currentRoles = await _context.UserRoles.Where(ur => ur.UserId == userId).ToListAsync();
        _context.UserRoles.RemoveRange(currentRoles);

        foreach (var role in targetRoles)
        {
            _context.UserRoles.Add(new UserRole
            {
                UserId = userId,
                RoleId = role.RoleId,
                CreatedAt = DateTime.UtcNow
            });
        }

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "user_roles",
            user.UserId,
            ActionType.UPDATE,
            new { username = user.Username, roles = oldRoleCodes },
            new { username = user.Username, roles = newRoleCodes },
            _auditContext?.GetCurrentUserId(),
            $"Cập nhật vai trò của '{user.Username}': [{string.Join(", ", oldRoleCodes)}] -> [{string.Join(", ", newRoleCodes)}].",
            _auditContext?.GetClientIpAddress()));

        await _context.SaveChangesAsync();
        _cache.Remove(PermissionAuthorizationHandler.CacheKey(userId)); // đổi role có hiệu lực ngay

        return await GetUserByIdAsync(userId);
    }

    public async Task<string> ResetPasswordAsync(Guid userId, bool isSysAdmin = true)
    {
        var user = await _context.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.UserId == userId);

        if (user == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy người dùng trong hệ thống.");
        }

        if (!isSysAdmin && user.UserRoles.Any(ur => ur.Role != null && string.Equals(ur.Role.RoleCode, "SYS", StringComparison.OrdinalIgnoreCase)))
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Chỉ quản trị hệ thống (SYS) mới có quyền đặt lại mật khẩu cho tài khoản SYS.");
        }

        var activeToken = await _context.RefreshTokens.Where(rt => rt.UserId == userId && rt.IsRevoked == false).ToListAsync();

        foreach (var token in activeToken)
        {
            token.IsRevoked = true;
        }

        var temporaryPassword = GenerateTemporaryPassword(12);
        user.PasswordHash = _passwordHasher.HashPassword(temporaryPassword);

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "users",
            user.UserId,
            ActionType.UPDATE,
            null,
            new { @event = "RESET_PASSWORD", username = user.Username, revokedTokenCount = activeToken.Count },
            _auditContext?.GetCurrentUserId(),
            $"Đặt lại mật khẩu cho tài khoản '{user.Username}' và thu hồi {activeToken.Count} phiên đăng nhập.",
            _auditContext?.GetClientIpAddress()));

        await _context.SaveChangesAsync();

        return temporaryPassword;
    }

    private static string GenerateTemporaryPassword(int length = 12)
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string special = "!@#$%^&*";
        const string all = upper + lower + digits + special;

        var chars = new char[length];
        chars[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        chars[3] = special[RandomNumberGenerator.GetInt32(special.Length)];

        for (int i = 4; i < length; i++)
        {
            chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        }

        for (int i = length - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
    }
}