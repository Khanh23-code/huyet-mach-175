using HuyetMach175.Modules.Audit.DTOs;
using HuyetMach175.Modules.Audit.Services;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Audit.Controllers;

[ApiController]
[Route("api/audit-logs")]
[Authorize]
[Tags("Audit.Logs")]
public class AuditLogsController : ControllerBase
{
    private readonly IAuditLogsService _auditLogsService;

    public AuditLogsController(IAuditLogsService auditLogsService)
    {
        _auditLogsService = auditLogsService;
    }

    [HttpGet]
    [HasPermission("AUDIT_VIEW")]
    [EndpointSummary("Tra cứu nhật ký kiểm toán hệ thống (audit_logs)")]
    [EndpointDescription(
        "Trả về danh sách nhật ký kiểm toán hệ thống (`audit_logs`) có phân trang, hỗ trợ lọc theo bảng dữ liệu (`tableName`), loại hành động (`actionType`), người thực hiện (`performedBy`), mã bản ghi (`recordId`), khoảng thời gian (`fromDate`/`toDate`) và từ khóa tìm kiếm (`search`).\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **AUDIT_VIEW** (vai trò SYS, MGT).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về danh sách nhật ký kiểm toán phân trang.\n" +
        "- 400 BadRequest: Tham số lọc hoặc phân trang không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền AUDIT_VIEW.")]
    [ProducesResponseType(typeof(AuditPagedResult<AuditLogDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetAuditLogs([FromQuery] AuditLogFilterDto filter)
    {
        var result = await _auditLogsService.GetAuditLogsAsync(filter);
        return Ok(result);
    }

    [HttpGet("tables")]
    [HasPermission("AUDIT_VIEW")]
    [EndpointSummary("Danh sách các bảng dữ liệu có trong nhật ký kiểm toán")]
    [EndpointDescription(
        "Trả về danh sách tên các bảng dữ liệu (`table_name`) phân biệt đang có bản ghi trong `audit_logs`, sắp xếp theo thứ tự bảng chữ cái để phục vụ bộ lọc.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **AUDIT_VIEW** (vai trò SYS, MGT).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về danh sách tên bảng dữ liệu.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền AUDIT_VIEW.")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetTableNames()
    {
        var tables = await _auditLogsService.GetDistinctTableNamesAsync();
        return Ok(tables);
    }

    [HttpGet("export")]
    [HasPermission("AUDIT_VIEW")]
    [EndpointSummary("Xuất nhật ký kiểm toán hệ thống ra tệp CSV")]
    [EndpointDescription(
        "Xuất danh sách nhật ký kiểm toán hệ thống (`audit_logs`) khớp bộ lọc hiện tại ra tệp CSV (mã hóa UTF-8 có BOM để mở chuẩn tiếng Việt trên Excel, tối đa 10.000 dòng mới nhất).\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **AUDIT_VIEW** (vai trò SYS, MGT).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về tệp `text/csv` để tải xuống.\n" +
        "- 400 BadRequest: Tham số lọc không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền AUDIT_VIEW.")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ExportAuditLogsCsv([FromQuery] AuditLogFilterDto filter)
    {
        var bytes = await _auditLogsService.ExportAuditLogsCsvAsync(filter);
        var fileName = $"audit-logs-{VietnamClock.ConvertUtcToVietnam(DateTime.UtcNow):yyyyMMdd-HHmmss}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    [HttpGet("blood-bags")]
    [HasPermission("AUDIT_VIEW")]
    [EndpointSummary("Tra cứu nhật ký vòng đời túi máu (blood_bag_status_logs)")]
    [EndpointDescription(
        "Trả về danh sách nhật ký chuyển đổi trạng thái túi máu (`blood_bag_status_logs`) có phân trang, hỗ trợ lọc theo mã túi (`barcode`/`bagId`), trạng thái nguồn/đích (`fromStatus`/`toStatus`), người thực hiện (`performedBy`), khoảng thời gian (`fromDate`/`toDate`) và từ khóa (`search`).\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **AUDIT_VIEW** (vai trò SYS, MGT).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về danh sách nhật ký vòng đời túi máu phân trang.\n" +
        "- 400 BadRequest: Tham số lọc hoặc phân trang không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền AUDIT_VIEW.")]
    [ProducesResponseType(typeof(AuditPagedResult<BagStatusAuditLogDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetBagStatusLogs([FromQuery] BagStatusLogFilterDto filter)
    {
        var result = await _auditLogsService.GetBagStatusLogsAsync(filter);
        return Ok(result);
    }
}
