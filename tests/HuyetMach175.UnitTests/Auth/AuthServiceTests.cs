using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Modules.Auth.DTOs.Auth;
using HuyetMach175.Modules.Auth.DTOs.Users;
using HuyetMach175.Modules.Auth.Services;
using HuyetMach175.SharedKernel.Exceptions;
using HuyetMach175.SharedKernel.Services;
using Microsoft.AspNetCore.Http;

namespace HuyetMach175.UnitTests.Auth;

public class AuthServiceTests
{
    private sealed class RecordingJwtTokenGenerator : IJwtTokenGenerator
    {
        public List<string> LastRoles { get; } = [];

        public (string Token, DateTime ExpiresAt) GenerateToken(
            Guid userId,
            string username,
            string fullName,
            Guid departmentId,
            IEnumerable<string> roles)
        {
            LastRoles.Clear();
            LastRoles.AddRange(roles);
            return ("fake-jwt-token", DateTime.UtcNow.AddHours(1));
        }
    }

    private sealed class StubRefreshTokenGenerator : IRefreshTokenGenerator
    {
        private int _counter;
        public string GenerateRefreshToken() => $"refresh-{++_counter}-{Guid.NewGuid():N}";
    }

    [Fact]
    public async Task LoginAsync_ExcludesInactiveRolesFromJwt()
    {
        await using var db = TestDbContextFactory.Create();
        var hasher = new BcryptPasswordHasher();
        var jwt = new RecordingJwtTokenGenerator();
        var service = new AuthService(db, hasher, jwt, new StubRefreshTokenGenerator());

        var dept = new Department { DepartmentCode = "DEP_CLIN", DepartmentName = "Lâm sàng" };
        var activeRole = new Role { RoleCode = "CLIN", RoleName = "Lâm sàng", IsActive = true };
        var inactiveRole = new Role { RoleCode = "NURSE", RoleName = "Điều dưỡng", IsActive = false };
        var user = new User
        {
            Department = dept,
            Username = "doctor1",
            StaffCode = "NV100",
            FullName = "BS Test",
            PasswordHash = hasher.HashPassword("Secret@123"),
            IsActive = true
        };
        user.UserRoles.Add(new UserRole { User = user, Role = activeRole });
        user.UserRoles.Add(new UserRole { User = user, Role = inactiveRole });

        db.Departments.Add(dept);
        db.Roles.AddRange(activeRole, inactiveRole);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var response = await service.LoginAsync(new LoginRequest
        {
            Username = "doctor1",
            Password = "Secret@123"
        });

        Assert.Equal(["CLIN"], jwt.LastRoles);
        Assert.Equal(["CLIN"], response.UserInfo.Roles);
        Assert.Equal("Lâm sàng", response.UserInfo.RoleNames["CLIN"]);
        Assert.False(response.UserInfo.RoleNames.ContainsKey("NURSE"));
    }

    [Fact]
    public async Task RefreshTokenAsync_ExcludesInactiveRolesFromJwt()
    {
        await using var db = TestDbContextFactory.Create();
        var hasher = new BcryptPasswordHasher();
        var jwt = new RecordingJwtTokenGenerator();
        var service = new AuthService(db, hasher, jwt, new StubRefreshTokenGenerator());

        var dept = new Department { DepartmentCode = "DEP_BBNK", DepartmentName = "Kho máu" };
        var activeRole = new Role { RoleCode = "BBNK", RoleName = "Ngân hàng máu", IsActive = true };
        var inactiveRole = new Role { RoleCode = "OLD_ROLE", RoleName = "Vai trò cũ", IsActive = false };
        var user = new User
        {
            Department = dept,
            Username = "bbnk1",
            StaffCode = "NV101",
            FullName = "KTV Test",
            PasswordHash = hasher.HashPassword("Secret@123"),
            IsActive = true
        };
        user.UserRoles.Add(new UserRole { User = user, Role = activeRole });
        user.UserRoles.Add(new UserRole { User = user, Role = inactiveRole });

        var token = new RefreshToken
        {
            Token = "valid-refresh-token",
            User = user,
            ExpiresAt = DateTime.UtcNow.AddDays(1),
            IsRevoked = false
        };

        db.Departments.Add(dept);
        db.Roles.AddRange(activeRole, inactiveRole);
        db.Users.Add(user);
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync();

        await service.RefreshTokenAsync(new LogoutRequest { RefreshToken = "valid-refresh-token" });

        Assert.Equal(["BBNK"], jwt.LastRoles);
        Assert.True(token.IsRevoked);
    }

    [Fact]
    public async Task LogoutAsync_Throws403_WhenRevokingAnotherUsersToken()
    {
        await using var db = TestDbContextFactory.Create();
        var service = new AuthService(db, new BcryptPasswordHasher(), new RecordingJwtTokenGenerator(), new StubRefreshTokenGenerator());

        var ownerId = Guid.NewGuid();
        var attackerId = Guid.NewGuid();
        db.RefreshTokens.Add(new RefreshToken
        {
            Token = "victim-token",
            UserId = ownerId,
            ExpiresAt = DateTime.UtcNow.AddDays(1),
            IsRevoked = false
        });
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.LogoutAsync(new LogoutRequest { RefreshToken = "victim-token" }, attackerId));

        Assert.Equal(StatusCodes.Status403Forbidden, ex.StatusCode);
        Assert.False(db.RefreshTokens.Single().IsRevoked);
    }

    [Fact]
    public async Task LogoutAsync_RevokesOwnRefreshToken()
    {
        await using var db = TestDbContextFactory.Create();
        var service = new AuthService(db, new BcryptPasswordHasher(), new RecordingJwtTokenGenerator(), new StubRefreshTokenGenerator());

        var userId = Guid.NewGuid();
        db.RefreshTokens.Add(new RefreshToken
        {
            Token = "my-token",
            UserId = userId,
            ExpiresAt = DateTime.UtcNow.AddDays(1),
            IsRevoked = false
        });
        await db.SaveChangesAsync();

        var result = await service.LogoutAsync(new LogoutRequest { RefreshToken = "my-token" }, userId);

        Assert.True(result);
        Assert.True(db.RefreshTokens.Single().IsRevoked);
    }

    [Fact]
    public async Task UpdateCurrentUserProfileAsync_Throws409_WhenEmailOrPhoneDuplicatesAnotherUser()
    {
        await using var db = TestDbContextFactory.Create();
        var service = new AuthService(db, new BcryptPasswordHasher(), new RecordingJwtTokenGenerator(), new StubRefreshTokenGenerator());

        var dept = new Department { DepartmentCode = "DEP", DepartmentName = "Khoa A" };
        var u1 = new User
        {
            Department = dept,
            Username = "u1",
            StaffCode = "NV1",
            FullName = "User 1",
            PasswordHash = "h",
            Email = "dup@huyetmach175.vn",
            PhoneNumber = "0901111111"
        };
        var u2 = new User
        {
            Department = dept,
            Username = "u2",
            StaffCode = "NV2",
            FullName = "User 2",
            PasswordHash = "h",
            Email = "u2@huyetmach175.vn",
            PhoneNumber = "0902222222"
        };
        db.Departments.Add(dept);
        db.Users.AddRange(u1, u2);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<HttpException>(() =>
            service.UpdateCurrentUserProfileAsync(u2.UserId, new UpdateProfileRequest
            {
                FullName = "User 2 Updated",
                Email = "  DUP@huyetmach175.vn ",
                PhoneNumber = " 0901111111 "
            }));

        Assert.Equal(StatusCodes.Status409Conflict, ex.StatusCode);
    }
}
