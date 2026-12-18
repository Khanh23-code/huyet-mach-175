using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Auth.DTOs.Auth;
using HuyetMach175.Modules.Auth.DTOs.Common;
using HuyetMach175.Modules.Auth.DTOs.Users;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using HuyetMach175.SharedKernel.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Auth.Services;

public class AuthService : IAuthService
{
    private readonly ApplicationDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly IAuditContextAccessor? _auditContext;

    public AuthService(
        ApplicationDbContext context,
        IPasswordHasher passwordHasher,
        IJwtTokenGenerator jwtTokenGenerator, 
        IRefreshTokenGenerator refreshTokenGenerator,
        IAuditContextAccessor? auditContext = null)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _jwtTokenGenerator = jwtTokenGenerator;
        _refreshTokenGenerator = refreshTokenGenerator;
        _auditContext = auditContext;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        var identifier = !string.IsNullOrWhiteSpace(request.StaffCode)
            ? request.StaffCode.Trim()
            : request.Username?.Trim();

        if (string.IsNullOrWhiteSpace(identifier))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vui lòng nhập tên đăng nhập hoặc mã nhân viên.");
        }

        var normalizedIdentifier = identifier.ToLower();

        var user = await _context.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Username.ToLower() == normalizedIdentifier || u.StaffCode.ToLower() == normalizedIdentifier);

        if (user == null)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Tên đăng nhập hoặc mật khẩu không chính xác.");
        }

        var clientIp = _auditContext?.GetClientIpAddress();

        if (!user.IsActive)
        {
            _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
                "users",
                user.UserId,
                ActionType.STATUS_CHANGE,
                null,
                new { @event = "LOGIN_FAILED", reason = "ACCOUNT_INACTIVE", username = user.Username },
                user.UserId,
                $"Đăng nhập thất bại cho tài khoản '{user.Username}': tài khoản đang bị khóa.",
                clientIp));
            await _context.SaveChangesAsync();
            throw new HttpException(StatusCodes.Status403Forbidden, "Tài khoản của bạn đã bị khóa hoặc vô hiệu hóa.");
        }

        bool isPasswordValid = _passwordHasher.VerifyPassword(request.Password, user.PasswordHash);

        if (!isPasswordValid)
        {
            _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
                "users",
                user.UserId,
                ActionType.STATUS_CHANGE,
                null,
                new { @event = "LOGIN_FAILED", reason = "INVALID_PASSWORD", username = user.Username },
                user.UserId,
                $"Đăng nhập thất bại cho tài khoản '{user.Username}': sai mật khẩu.",
                clientIp));
            await _context.SaveChangesAsync();
            throw new HttpException(StatusCodes.Status400BadRequest, "Tên đăng nhập hoặc mật khẩu không chính xác.");
        }

        var loginNow = DateTime.UtcNow;
        user.LastLoginAt = loginNow;

        var roleCodes = user.UserRoles
            .Where(ur => ur.Role != null && ur.Role.IsActive)
            .Select(ur => ur.Role!.RoleCode)
            .Distinct()
            .ToList();

        var (accessToken, expireAt) = _jwtTokenGenerator.GenerateToken(
            user.UserId, 
            user.Username, 
            user.FullName, 
            user.DepartmentId, 
            roleCodes);

        string refreshToken = _refreshTokenGenerator.GenerateRefreshToken();

        _context.RefreshTokens.Add(new RefreshToken
        {
            Token = refreshToken,
            UserId = user.UserId,
            ExpiresAt = loginNow.AddDays(7),
            IsRevoked = false,
            CreatedAt = loginNow
        });

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "users",
            user.UserId,
            ActionType.STATUS_CHANGE,
            null,
            new { @event = "LOGIN_SUCCESS", username = user.Username, roles = roleCodes },
            user.UserId,
            $"Đăng nhập thành công vào hệ thống (tài khoản '{user.Username}').",
            clientIp,
            loginNow));

        await _context.SaveChangesAsync();

        return new LoginResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            ExpireAt = expireAt,
            UserInfo = await GetCurrentUserAsync(user.UserId)
        };
    }

    public async Task<bool> LogoutAsync(LogoutRequest request, Guid currentUserId)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Refresh Token không được để trống.");
        }

        var tokenEntity = await _context.RefreshTokens.FirstOrDefaultAsync(t => t.Token == request.RefreshToken);

        if (tokenEntity != null)
        {
            if (tokenEntity.UserId != currentUserId)
            {
                throw new HttpException(StatusCodes.Status403Forbidden, "Bạn không có quyền thu hồi phiên đăng nhập của người dùng khác.");
            }

            if (!tokenEntity.IsRevoked)
            {
                tokenEntity.IsRevoked = true;
                _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
                    "users",
                    currentUserId,
                    ActionType.STATUS_CHANGE,
                    null,
                    new { @event = "LOGOUT" },
                    currentUserId,
                    "Người dùng đăng xuất và thu hồi Refresh Token.",
                    _auditContext?.GetClientIpAddress()));
                await _context.SaveChangesAsync();
            }
        }

        return true;
    }

    public async Task<RefreshTokenResponse> RefreshTokenAsync(LogoutRequest request)
    {
        if (request == null)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Refresh Token không được để trống.");
        }

        var tokenEntity = await _context.RefreshTokens
            .Include(t => t.User)
            .ThenInclude(u => u!.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(t => t.Token == request.RefreshToken);

        if (tokenEntity == null || tokenEntity.IsRevoked || tokenEntity.ExpiresAt < DateTime.UtcNow)
        {
            throw new HttpException(StatusCodes.Status401Unauthorized, "Refresh Token không hợp lệ hoặc đã hết hạn.");
        }

        var user = tokenEntity.User;

        if (user == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Tài khoản người dùng không tồn tại.");
        }

        if (!user.IsActive)
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Tài khoản người dùng đã bị khóa hoặc vô hiệu hóa.");
        }

        var roleCodes = user.UserRoles
            .Where(ur => ur.Role != null && ur.Role.IsActive)
            .Select(ur => ur.Role!.RoleCode)
            .Distinct()
            .ToList();

        tokenEntity.IsRevoked = true;
        var (newAccesToken, newExpiredAt) = _jwtTokenGenerator.GenerateToken(
            tokenEntity.UserId,
            user.Username,
            user.FullName,
            user.DepartmentId,
            roleCodes);

        var newRefreshToken = _refreshTokenGenerator.GenerateRefreshToken();

        _context.RefreshTokens.Add(new RefreshToken
        {
            Token = newRefreshToken,
            UserId = user.UserId,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            IsRevoked = false,
            CreatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();

        return new RefreshTokenResponse
        {
            NewAccessToken = newAccesToken,
            NewRefreshToken = newRefreshToken,
            NewExpiredAt = newExpiredAt,
        };
    }

    public async Task<UserInfoDto> GetCurrentUserAsync(Guid userId)
    {
        var user = await _context.Users
            .Include(u => u.Department)
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                    .ThenInclude(r => r!.RolePermissions)
                        .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(u => u.UserId == userId);

        if (user == null || !user.IsActive)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy thông tin người dùng hoặc tài khoản đã bị vô hiệu hóa.");
        }

        var activeRoles = user.UserRoles
            .Where(ur => ur.Role != null && ur.Role.IsActive)
            .Select(ur => ur.Role!)
            .ToList();

        var roleCodes = activeRoles
            .Select(r => r.RoleCode)
            .Distinct()
            .ToList();

        var roleNames = activeRoles
            .GroupBy(r => r.RoleCode)
            .ToDictionary(g => g.Key, g => g.First().RoleName);

        var permissions = activeRoles
            .SelectMany(r => r.RolePermissions)
            .Where(rp => rp.Permission != null)
            .Select(rp => rp.Permission!.PermissionCode)
            .Distinct()
            .OrderBy(p => p)
            .ToList();

        return new UserInfoDto
        {
            UserId = user.UserId,
            StaffCode = user.StaffCode,
            Username = user.Username,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            DepartmentId = user.DepartmentId,
            DepartmentName = user.Department?.DepartmentName ?? string.Empty,
            Roles = roleCodes,
            RoleNames = roleNames,
            Permissions = permissions
        };
    }

    public async Task<UserInfoDto> UpdateCurrentUserProfileAsync(Guid userId, UpdateProfileRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.FullName))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Họ và tên không được để trống.",
                new Dictionary<string, string> { ["fullName"] = "Họ và tên không được để trống" });
        }

        var fullName = request.FullName.Trim();
        if (fullName.Length > 100)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Họ và tên tối đa 100 ký tự.",
                new Dictionary<string, string> { ["fullName"] = "Họ và tên tối đa 100 ký tự" });
        }

        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();
        if (email != null && email.Length > 100)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Email tối đa 100 ký tự.",
                new Dictionary<string, string> { ["email"] = "Email tối đa 100 ký tự" });
        }

        var phone = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        if (phone != null && phone.Length > 15)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Số điện thoại tối đa 15 ký tự.",
                new Dictionary<string, string> { ["phoneNumber"] = "Số điện thoại tối đa 15 ký tự" });
        }

        var user = await _context.Users.FirstOrDefaultAsync(u => u.UserId == userId);

        if (user == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy thông tin người dùng trong hệ thống.");
        }

        var errors = new Dictionary<string, string>();
        var others = _context.Users.AsNoTracking().Where(u => u.UserId != userId);

        if (email != null && await others.AnyAsync(u => u.Email != null && u.Email.ToLower() == email))
        {
            errors["email"] = "Email đã được sử dụng";
        }

        if (phone != null && await others.AnyAsync(u => u.PhoneNumber == phone))
        {
            errors["phoneNumber"] = "Số điện thoại đã được sử dụng";
        }

        if (errors.Count > 0)
        {
            throw new HttpException(StatusCodes.Status409Conflict, "Dữ liệu bị trùng với người dùng khác", errors);
        }

        var oldProfile = new
        {
            fullName = user.FullName,
            email = user.Email,
            phoneNumber = user.PhoneNumber
        };

        user.FullName = fullName;
        user.Email = email;
        user.PhoneNumber = phone;

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "users",
            user.UserId,
            ActionType.UPDATE,
            oldProfile,
            new { fullName = user.FullName, email = user.Email, phoneNumber = user.PhoneNumber },
            userId,
            $"Người dùng '{user.Username}' tự cập nhật thông tin hồ sơ cá nhân.",
            _auditContext?.GetClientIpAddress()));

        await _context.SaveChangesAsync();

        return await GetCurrentUserAsync(userId);
    }
}