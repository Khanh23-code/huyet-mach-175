using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Modules.Auth.DTOs.Roles;
using HuyetMach175.Modules.Auth.Services;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;

namespace HuyetMach175.UnitTests.Auth;

public class RolesServiceTests
{
    [Fact]
    public async Task UpdateRolePermissionsAsync_Throws403_WhenTargetRoleIsSys()
    {
        await using var db = TestDbContextFactory.Create();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new RolesService(db, cache);

        var sysRole = new Role { RoleCode = "SYS", RoleName = "System Admin", IsActive = true };
        var perm = new Permission { PermissionCode = "LAB_EDIT", PermissionName = "Lab Edit", ModuleCode = "LAB", ModuleName = "Lab" };
        db.Roles.Add(sysRole);
        db.Permissions.Add(perm);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateRolePermissionsAsync(sysRole.RoleId, new UpdateRolePermissionsRequest
            {
                PermissionIds = [perm.PermissionId]
            }));

        Assert.Equal(StatusCodes.Status403Forbidden, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateRolePermissionsAsync_AllowsUpdatingNonSysRole()
    {
        await using var db = TestDbContextFactory.Create();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new RolesService(db, cache);

        var donRole = new Role { RoleCode = "DON", RoleName = "Donation Staff", IsActive = true };
        var perm = new Permission { PermissionCode = "DONORS_VIEW", PermissionName = "View Donors", ModuleCode = "DONORS", ModuleName = "Donors" };
        db.Roles.Add(donRole);
        db.Permissions.Add(perm);
        await db.SaveChangesAsync();

        var result = await service.UpdateRolePermissionsAsync(donRole.RoleId, new UpdateRolePermissionsRequest
        {
            PermissionIds = [perm.PermissionId]
        });

        Assert.Contains(perm.PermissionId, result.AssignedPermissionIds);
    }
}
