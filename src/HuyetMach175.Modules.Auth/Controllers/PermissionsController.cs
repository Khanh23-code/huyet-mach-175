using HuyetMach175.Modules.Auth.DTOs.Permissions;
using HuyetMach175.Modules.Auth.Services;
using HuyetMach175.SharedKernel.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Auth.Controllers
{
    [ApiController]
    [Route("api/permissions")]
    [Authorize]
    [Tags("Identity.Permissions")]
    public class PermissionsController : ControllerBase
    {
        private readonly IPermissionsService _permissionsService;

        public PermissionsController(IPermissionsService permissionsService)
        {
            _permissionsService = permissionsService;
        }

        [HttpGet]
        [HasPermission("ROLES_VIEW")]
        [EndpointSummary("Lấy danh sách tất cả các quyền hạn trong hệ thống")]
        [EndpointDescription(
            "Trả về toàn bộ danh mục các quyền hạn (permissions) được định nghĩa trong hệ thống, bao gồm mã quyền, tên quyền, mã module, tên module, loại thao tác (`VIEW`, `EDIT`, `APPROVE`, `CANCEL`) và mô tả chi tiết.\n\n" +
            "Thường dùng để hiển thị danh mục quyền của hệ thống hoặc phục vụ cấu hình cấp quyền động.\n\n" +
            "**Yêu cầu quyền truy cập:** Bearer Token của người dùng có quyền **ROLES_VIEW**.\n\n" +
            "**HTTP Response:**" +
            "\n- 200 OK: Trả về danh sách tất cả các quyền hạn trong hệ thống." +
            "\n- 401 Unauthorized: Người dùng chưa xác thực hoặc token không hợp lệ." +
            "\n- 403 Forbidden: Người dùng không có quyền ROLES_VIEW.")]
        [ProducesResponseType(typeof(List<PermissionDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetAllPermissionsAsync()
        {
            var permissions = await _permissionsService.GetAllPermissionsAsync();
            return Ok(permissions);
        }
    }
}