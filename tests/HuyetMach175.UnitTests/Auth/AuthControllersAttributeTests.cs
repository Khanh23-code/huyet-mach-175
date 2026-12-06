using System.Reflection;
using HuyetMach175.Modules.Auth.Controllers;
using HuyetMach175.SharedKernel.Authorization;
using Microsoft.AspNetCore.Authorization;

namespace HuyetMach175.UnitTests.Auth;

public class AuthControllersAttributeTests
{
    [Fact]
    public void DepartmentsController_UsesHasPermissionUsersView_WithoutHardcodedRoles()
    {
        var type = typeof(DepartmentsController);
        var hasPerm = type.GetCustomAttribute<HasPermissionAttribute>();
        var roleAuthAttrs = type.GetCustomAttributes<AuthorizeAttribute>(inherit: false)
            .Where(a => !string.IsNullOrWhiteSpace(a.Roles));

        Assert.NotNull(hasPerm);
        Assert.Equal("USERS_VIEW", hasPerm!.Permission);
        Assert.Empty(roleAuthAttrs);
    }

    [Fact]
    public void RolesController_GetRolesAsync_RequiresRolesViewPermission()
    {
        var method = typeof(RolesController).GetMethod(nameof(RolesController.GetRolesAsync));
        Assert.NotNull(method);

        var hasPerm = method!.GetCustomAttribute<HasPermissionAttribute>();
        Assert.NotNull(hasPerm);
        Assert.Equal("ROLES_VIEW", hasPerm!.Permission);
    }

    [Fact]
    public void UsersController_ResetPasswordAsync_UsesHasPermissionUsersEdit_WithoutHardcodedRoles()
    {
        var method = typeof(UsersController).GetMethod(nameof(UsersController.ResetPasswordAsync));
        Assert.NotNull(method);

        var hasPerm = method!.GetCustomAttribute<HasPermissionAttribute>();
        var roleAuthAttrs = method!.GetCustomAttributes<AuthorizeAttribute>(inherit: false)
            .Where(a => !string.IsNullOrWhiteSpace(a.Roles));

        Assert.NotNull(hasPerm);
        Assert.Equal("USERS_EDIT", hasPerm!.Permission);
        Assert.Empty(roleAuthAttrs);
    }
}
