using HuyetMach175.Api.Data;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Auth.Authorization;
using HuyetMach175.Modules.Auth.DTOs;
using HuyetMach175.Modules.Auth.DTOs.Roles;
using HuyetMach175.Modules.Auth.Mappings;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Common;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HuyetMach175.Modules.Auth.Services;

public class RolesService : IRolesService
{
    private readonly ApplicationDbContext _context;
    private readonly IMemoryCache _cache;
    private readonly IAuditContextAccessor? _auditContext;

    public RolesService(
        ApplicationDbContext context,
        IMemoryCache cache,
        IAuditContextAccessor? auditContext = null)
    {
        _context = context;
        _cache = cache;
        _auditContext = auditContext;
    }

    /// <summary>Xoá cache quyền của mọi user thuộc role (gọi SAU khi SaveChanges).</summary>
    private async Task EvictPermissionCacheForRoleAsync(Guid roleId)
    {
        var userIds = await _context.UserRoles
            .AsNoTracking()
            .Where(ur => ur.RoleId == roleId)
            .Select(ur => ur.UserId)
            .Distinct()
            .ToListAsync();

        foreach (var id in userIds)
        {
            _cache.Remove(PermissionAuthorizationHandler.CacheKey(id));
        }
    }

    public async Task<List<RoleDto>> GetRolesAsync()
    {
        var roles = await _context.Roles
            .AsNoTracking()
            .OrderBy(r => r.RoleId)
            .Select(RoleMappings.ProjectToDto)
            .ToListAsync();

        return roles;
    }

    public async Task<RoleDto> GetRoleByIdAsync(Guid roleId)
    {
        var role = await _context.Roles
            .AsNoTracking()
            .Where(r => r.RoleId == roleId)
            .Select(RoleMappings.ProjectToDto)
            .FirstOrDefaultAsync();

        if (role == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy vai trò trong hệ thống.");
        }

        return role;
    }

    public async Task<RoleDto> CreateRoleAsync(CreateRoleRequest request)
    {
        string roleCode = request.RoleCode.Trim().ToUpperInvariant();
        string roleName = request.RoleName.Trim();

        var errors = new Dictionary<string, string>();

        if (await _context.Roles.AnyAsync(r => r.RoleCode == roleCode))
            errors["roleCode"] = "Mã vai trò đã tồn tại";

        if (await _context.Roles.AnyAsync(r => r.RoleName.ToLower() == roleName.ToLower()))
            errors["roleName"] = "Tên vai trò đã tồn tại";

        if (errors.Count > 0)
            throw new HttpException(StatusCodes.Status409Conflict, "Dữ liệu bị trùng với vai trò khác", errors);

        var newRole = new Role
        {
            RoleCode = roleCode,
            RoleName = roleName,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            IsActive = true
        };

        _context.Roles.Add(newRole);
        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "roles",
            newRole.RoleId,
            ActionType.INSERT,
            null,
            new
            {
                roleCode = newRole.RoleCode,
                roleName = newRole.RoleName,
                description = newRole.Description,
                isActive = newRole.IsActive
            },
            _auditContext?.GetCurrentUserId(),
            $"Tạo mới vai trò '{newRole.RoleCode}' ({newRole.RoleName}).",
            _auditContext?.GetClientIpAddress()));
        await _context.SaveChangesAsync();

        return new RoleDto
        {
            RoleId = newRole.RoleId,
            RoleCode = newRole.RoleCode,
            RoleName = newRole.RoleName,
            Description = newRole.Description,
            IsActive = newRole.IsActive,
            UsersCount = 0
        };
    }

    public async Task<RoleDto> UpdateRoleAsync(Guid roleId, UpdateRoleRequest request)
    {
        var role = await _context.Roles.FindAsync(roleId);

        if (role == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy vai trò.");
        }

        if (string.IsNullOrWhiteSpace(request.RoleName))
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Vui lòng nhập tên vai trò.",
                new Dictionary<string, string> { ["roleName"] = "Vui lòng nhập tên vai trò" });
        }

        string newName = request.RoleName.Trim();

        if (newName.Length > 50)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Tên vai trò tối đa 50 ký tự.",
                new Dictionary<string, string> { ["roleName"] = "Tên vai trò tối đa 50 ký tự" });
        }

        if (await _context.Roles.AnyAsync(r => r.RoleId != roleId && r.RoleName.ToLower() == newName.ToLower()))
        {
            throw new HttpException(StatusCodes.Status409Conflict, "Dữ liệu bị trùng với vai trò khác",
                new Dictionary<string, string> { ["roleName"] = "Tên vai trò đã tồn tại" });
        }

        var oldRoleState = new
        {
            roleName = role.RoleName,
            description = role.Description
        };

        role.RoleName = newName;
        role.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "roles",
            role.RoleId,
            ActionType.UPDATE,
            oldRoleState,
            new { roleName = role.RoleName, description = role.Description },
            _auditContext?.GetCurrentUserId(),
            $"Cập nhật thông tin vai trò '{role.RoleCode}'.",
            _auditContext?.GetClientIpAddress()));

        await _context.SaveChangesAsync();

        return await GetRoleByIdAsync(roleId);
    }

    public async Task<RoleDto> UpdateRoleStatusAsync(Guid roleId, UpdateRoleStatusRequest? request = null, bool force = false)
    {
        var role = await _context.Roles.FirstOrDefaultAsync(r => r.RoleId == roleId);

        if (role == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy vai trò trong hệ thống.");
        }

        bool targetStatus = request?.IsActive ?? !role.IsActive;

        if (role.IsActive == targetStatus)
        {
            return await GetRoleByIdAsync(roleId);
        }

        if (!targetStatus)
        {
            if (string.Equals(role.RoleCode, "SYS", StringComparison.OrdinalIgnoreCase))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Không thể vô hiệu hóa vai trò quản trị hệ thống (SYS).");
            }

            var userIds = await _context.UserRoles
                .Where(ur => ur.RoleId == roleId)
                .Select(ur => ur.UserId)
                .Distinct()
                .ToListAsync();

            if (userIds.Count > 0)
            {
                if (!force)
                {
                    throw new HttpException(StatusCodes.Status400BadRequest, $"Vai trò này hiện đang được gán cho {userIds.Count} người dùng. Vui lòng xác nhận với tham số force=true để tiếp tục.");
                }

                var activeTokens = await _context.RefreshTokens
                    .Where(rt => !rt.IsRevoked && userIds.Contains(rt.UserId))
                    .ToListAsync();

                foreach (var token in activeTokens)
                {
                    token.IsRevoked = true;
                }
            }
        }

        var oldIsActive = role.IsActive;
        role.IsActive = targetStatus;
        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "roles",
            role.RoleId,
            ActionType.STATUS_CHANGE,
            new { roleCode = role.RoleCode, isActive = oldIsActive },
            new { roleCode = role.RoleCode, isActive = role.IsActive, force },
            _auditContext?.GetCurrentUserId(),
            targetStatus
                ? $"Kích hoạt vai trò '{role.RoleCode}'."
                : $"Vô hiệu hóa vai trò '{role.RoleCode}'.",
            _auditContext?.GetClientIpAddress()));
        await _context.SaveChangesAsync();
        await EvictPermissionCacheForRoleAsync(roleId);

        return await GetRoleByIdAsync(roleId);
    }

    public async Task<RolePermissionsDto> GetRolePermissionsAsync(Guid roleId)
    {
        var role = await _context.Roles
            .AsNoTracking()
            .Include(r => r.UserRoles)
            .Include(r => r.RolePermissions)
            .FirstOrDefaultAsync(r => r.RoleId == roleId);

        if (role == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy vai trò trong hệ thống.");
        }

        var assignedPermissionIds = role.RolePermissions
            .Select(rp => rp.PermissionId)
            .ToHashSet();

        var allPermissions = await _context.Permissions
            .AsNoTracking()
            .OrderBy(p => p.ModuleCode)
            .ThenBy(p => p.PermissionId)
            .ToListAsync();

        var permissions = allPermissions.Select(p =>
            PermissionMappings.ToDto(p, assignedPermissionIds.Contains(p.PermissionId))
        ).ToList();

        return new RolePermissionsDto
        {
            RoleId = role.RoleId,
            RoleCode = role.RoleCode,
            RoleName = role.RoleName,
            Description = role.Description,
            IsActive = role.IsActive,
            UsersCount = role.UserRoles.Count,
            AssignedPermissionIds = assignedPermissionIds.OrderBy(id => id).ToList(),
            Permissions = permissions
        };
    }

    public async Task<RolePermissionsDto> UpdateRolePermissionsAsync(Guid roleId, UpdateRolePermissionsRequest request)
    {
        var role = await _context.Roles
            .Include(r => r.RolePermissions)
            .FirstOrDefaultAsync(r => r.RoleId == roleId);

        if (role == null)
        {
            throw new HttpException(StatusCodes.Status404NotFound, "Không tìm thấy vai trò trong hệ thống.");
        }

        if (string.Equals(role.RoleCode, "SYS", StringComparison.OrdinalIgnoreCase))
        {
            throw new HttpException(StatusCodes.Status403Forbidden, "Không thể chỉnh sửa quyền hạn của vai trò quản trị hệ thống (SYS).");
        }

        var distinctPermissionIds = (request.PermissionIds ?? new List<Guid>())
            .Distinct()
            .ToList();

        if (distinctPermissionIds.Count > 0)
        {
            var matchedCodes = await _context.Permissions
                .AsNoTracking()
                .Where(p => distinctPermissionIds.Contains(p.PermissionId))
                .Select(p => p.PermissionCode)
                .ToListAsync();

            if (matchedCodes.Count != distinctPermissionIds.Count)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Một hoặc nhiều mã quyền không hợp lệ.");
            }

            var sodConflicts = SodConflictRules.FindConflicts(matchedCodes);
            if (sodConflicts.Count > 0)
            {
                var detail = string.Join(" ", sodConflicts.Select(c =>
                    $"[{c.MakerPermission} + {c.CheckerPermission}]: {c.Reason}"));
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Vi phạm quy tắc phân tách nhiệm vụ (SoD), không thể gán đồng thời cặp quyền Maker - Checker cho cùng một vai trò. {detail}");
            }
        }

        var oldPermissionIds = role.RolePermissions
            .Select(rp => rp.PermissionId)
            .OrderBy(id => id)
            .ToList();

        var toRemove = role.RolePermissions
            .Where(rp => !distinctPermissionIds.Contains(rp.PermissionId))
            .ToList();

        foreach (var rp in toRemove)
        {
            _context.RolePermissions.Remove(rp);
        }

        var currentPermissionIds = role.RolePermissions
            .Select(rp => rp.PermissionId)
            .ToHashSet();

        var addedCount = 0;
        foreach (var permId in distinctPermissionIds)
        {
            if (!currentPermissionIds.Contains(permId))
            {
                _context.RolePermissions.Add(new RolePermission
                {
                    RoleId = roleId,
                    PermissionId = permId,
                    CreatedAt = DateTime.UtcNow
                });
                addedCount++;
            }
        }

        _context.AuditLogs.Add(AuditLogHelper.CreateAuditLog(
            "role_permissions",
            role.RoleId,
            ActionType.UPDATE,
            new { roleCode = role.RoleCode, permissionCount = oldPermissionIds.Count, permissionIds = oldPermissionIds },
            new
            {
                roleCode = role.RoleCode,
                permissionCount = distinctPermissionIds.Count,
                addedCount,
                removedCount = toRemove.Count,
                permissionIds = distinctPermissionIds.OrderBy(id => id).ToList()
            },
            _auditContext?.GetCurrentUserId(),
            $"Cập nhật ma trận quyền cho vai trò '{role.RoleCode}' (+{addedCount} / -{toRemove.Count}, tổng {distinctPermissionIds.Count} quyền).",
            _auditContext?.GetClientIpAddress()));

        await _context.SaveChangesAsync();
        await EvictPermissionCacheForRoleAsync(roleId);

        return await GetRolePermissionsAsync(roleId);
    }
}