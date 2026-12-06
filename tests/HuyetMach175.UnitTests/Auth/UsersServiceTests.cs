using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Modules.Auth.DTOs.Users;
using HuyetMach175.Modules.Auth.Services;
using HuyetMach175.SharedKernel.Exceptions;
using HuyetMach175.SharedKernel.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;

namespace HuyetMach175.UnitTests.Auth;

public class UsersServiceTests
{
    [Fact]
    public async Task UpdateUserAsync_Throws403_WhenNonSysAdminEditsSysUser()
    {
        await using var db = TestDbContextFactory.Create();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new UsersService(db, new BcryptPasswordHasher(), cache);

        var dept = new Department { DepartmentCode = "DEP_ADMIN", DepartmentName = "IT" };
        var sysRole = new Role { RoleCode = "SYS", RoleName = "SysAdmin", IsActive = true };
        var sysUser = new User
        {
            Department = dept,
            Username = "admin",
            StaffCode = "NV001",
            FullName = "Admin",
            PasswordHash = "h",
            IsActive = true
        };
        sysUser.UserRoles.Add(new UserRole { User = sysUser, Role = sysRole });

        db.Departments.Add(dept);
        db.Roles.Add(sysRole);
        db.Users.Add(sysUser);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateUserAsync(sysUser.UserId, new UpdateUserRequest
            {
                FullName = "Hacked",
                DepartmentId = dept.DepartmentId
            }, isSysAdmin: false));

        Assert.Equal(StatusCodes.Status403Forbidden, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateUserStatusAsync_Throws400_WhenLockingSelf()
    {
        await using var db = TestDbContextFactory.Create();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new UsersService(db, new BcryptPasswordHasher(), cache);

        var dept = new Department { DepartmentCode = "DEP", DepartmentName = "Khoa" };
        var role = new Role { RoleCode = "CLIN", RoleName = "Clinical", IsActive = true };
        var user = new User
        {
            Department = dept,
            Username = "clin1",
            StaffCode = "NV002",
            FullName = "Clin User",
            PasswordHash = "h",
            IsActive = true
        };
        user.UserRoles.Add(new UserRole { User = user, Role = role });
        db.Departments.Add(dept);
        db.Roles.Add(role);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateUserStatusAsync(user.UserId, new UpdateUserStatusRequest { IsActive = false }, currentUserId: user.UserId, isSysAdmin: false));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateUserStatusAsync_Throws403_WhenNonSysAdminLocksSysUser()
    {
        await using var db = TestDbContextFactory.Create();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new UsersService(db, new BcryptPasswordHasher(), cache);

        var dept = new Department { DepartmentCode = "DEP", DepartmentName = "IT" };
        var sysRole = new Role { RoleCode = "SYS", RoleName = "SysAdmin", IsActive = true };
        var sysUser = new User
        {
            Department = dept,
            Username = "sys1",
            StaffCode = "NV001",
            FullName = "Sys 1",
            PasswordHash = "h",
            IsActive = true
        };
        sysUser.UserRoles.Add(new UserRole { User = sysUser, Role = sysRole });
        db.Departments.Add(dept);
        db.Roles.Add(sysRole);
        db.Users.Add(sysUser);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateUserStatusAsync(sysUser.UserId, new UpdateUserStatusRequest { IsActive = false }, currentUserId: Guid.NewGuid(), isSysAdmin: false));

        Assert.Equal(StatusCodes.Status403Forbidden, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateUserStatusAsync_Throws400_WhenLockingLastActiveSysUser()
    {
        await using var db = TestDbContextFactory.Create();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new UsersService(db, new BcryptPasswordHasher(), cache);

        var dept = new Department { DepartmentCode = "DEP", DepartmentName = "IT" };
        var sysRole = new Role { RoleCode = "SYS", RoleName = "SysAdmin", IsActive = true };
        var sysUser = new User
        {
            Department = dept,
            Username = "sys1",
            StaffCode = "NV001",
            FullName = "Sys 1",
            PasswordHash = "h",
            IsActive = true
        };
        sysUser.UserRoles.Add(new UserRole { User = sysUser, Role = sysRole });
        db.Departments.Add(dept);
        db.Roles.Add(sysRole);
        db.Users.Add(sysUser);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateUserStatusAsync(sysUser.UserId, new UpdateUserStatusRequest { IsActive = false }, currentUserId: Guid.NewGuid(), isSysAdmin: true));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateUserRolesAsync_Throws400_WhenAssigningInactiveRole()
    {
        await using var db = TestDbContextFactory.Create();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new UsersService(db, new BcryptPasswordHasher(), cache);

        var dept = new Department { DepartmentCode = "DEP", DepartmentName = "Khoa" };
        var activeRole = new Role { RoleCode = "CLIN", RoleName = "Clin", IsActive = true };
        var inactiveRole = new Role { RoleCode = "NURSE", RoleName = "Nurse", IsActive = false };
        var user = new User
        {
            Department = dept,
            Username = "clin1",
            StaffCode = "NV002",
            FullName = "Clin User",
            PasswordHash = "h",
            IsActive = true
        };
        user.UserRoles.Add(new UserRole { User = user, Role = activeRole });
        db.Departments.Add(dept);
        db.Roles.AddRange(activeRole, inactiveRole);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateUserRolesAsync(user.UserId, new UpdateUserRolesRequest { UserRoles = [inactiveRole.RoleId] }, isSysAdmin: true));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task ResetPasswordAsync_GeneratesStrongRandomPasswordAndRevokesTokens()
    {
        await using var db = TestDbContextFactory.Create();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var hasher = new BcryptPasswordHasher();
        var service = new UsersService(db, hasher, cache);

        var dept = new Department { DepartmentCode = "DEP", DepartmentName = "Khoa" };
        var role = new Role { RoleCode = "DON", RoleName = "Donation", IsActive = true };
        var user = new User
        {
            Department = dept,
            Username = "don1",
            StaffCode = "NV005",
            FullName = "Don User",
            PasswordHash = hasher.HashPassword("oldpassword"),
            IsActive = true
        };
        user.UserRoles.Add(new UserRole { User = user, Role = role });
        var token = new RefreshToken
        {
            Token = "active-refresh",
            User = user,
            ExpiresAt = DateTime.UtcNow.AddDays(5),
            IsRevoked = false
        };
        db.Departments.Add(dept);
        db.Roles.Add(role);
        db.Users.Add(user);
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync();

        var tempPassword = await service.ResetPasswordAsync(user.UserId, isSysAdmin: true);

        Assert.NotEqual("password123", tempPassword);
        Assert.True(tempPassword.Length >= 12);
        Assert.True(hasher.VerifyPassword(tempPassword, user.PasswordHash));
        Assert.True(token.IsRevoked);
    }

    [Fact]
    public async Task ResetPasswordAsync_Throws403_WhenNonSysAdminResetsSysUser()
    {
        await using var db = TestDbContextFactory.Create();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new UsersService(db, new BcryptPasswordHasher(), cache);

        var dept = new Department { DepartmentCode = "DEP", DepartmentName = "IT" };
        var sysRole = new Role { RoleCode = "SYS", RoleName = "SysAdmin", IsActive = true };
        var sysUser = new User
        {
            Department = dept,
            Username = "sys1",
            StaffCode = "NV001",
            FullName = "Sys 1",
            PasswordHash = "h",
            IsActive = true
        };
        sysUser.UserRoles.Add(new UserRole { User = sysUser, Role = sysRole });
        db.Departments.Add(dept);
        db.Roles.Add(sysRole);
        db.Users.Add(sysUser);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.ResetPasswordAsync(sysUser.UserId, isSysAdmin: false));

        Assert.Equal(StatusCodes.Status403Forbidden, ex.StatusCode);
    }
}
