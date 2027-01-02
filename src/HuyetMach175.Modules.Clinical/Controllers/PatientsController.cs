using HuyetMach175.Modules.Clinical.DTOs.Common;
using HuyetMach175.Modules.Clinical.DTOs.Patients;
using HuyetMach175.Modules.Clinical.Services;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Clinical.Controllers;

[ApiController]
[Route("api/patients")]
[Authorize]
[Tags("Clinical.Patients")]
public class PatientsController : ControllerBase
{
    private readonly IPatientsService _patientsService;

    public PatientsController(IPatientsService patientsService)
    {
        _patientsService = patientsService;
    }

    [HttpGet]
    [HasPermission("BLOOD_REQUEST_VIEW")]
    [EndpointSummary("Tra cứu danh sách hồ sơ bệnh nhân")]
    [EndpointDescription(
        "Tìm kiếm và phân trang hồ sơ bệnh nhân theo mã hồ sơ (PID), họ tên hoặc ghi chú tiền sử truyền máu.\n\n" +
        "**Yêu cầu quyền truy cập:** **BLOOD_REQUEST_VIEW**.\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về danh sách hồ sơ bệnh nhân phân trang.\n" +
        "- 400 BadRequest: Tham số phân trang không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền truy cập.")]
    [ProducesResponseType(typeof(PagedResult<PatientDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetPatients([FromQuery] PatientFilterDto filter)
    {
        var result = await _patientsService.GetPatientsAsync(filter);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [HasPermission("BLOOD_REQUEST_VIEW")]
    [EndpointSummary("Xem chi tiết một hồ sơ bệnh nhân")]
    [EndpointDescription(
        "Trả về đầy đủ thông tin hành chính, nhóm máu đã được phòng xét nghiệm khẳng định và tiền sử kháng thể bất thường của bệnh nhân.\n\n" +
        "**Yêu cầu quyền truy cập:** **BLOOD_REQUEST_VIEW**.\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về chi tiết hồ sơ bệnh nhân.\n" +
        "- 400 BadRequest: Mã định danh không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền truy cập.\n" +
        "- 404 NotFound: Không tìm thấy hồ sơ bệnh nhân.")]
    [ProducesResponseType(typeof(PatientDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPatientById([FromRoute] Guid id)
    {
        var result = await _patientsService.GetPatientByIdAsync(id);
        return Ok(result);
    }

    [HttpPost]
    [HasPermission("BLOOD_REQUEST_EDIT")]
    [EndpointSummary("Tạo mới hồ sơ bệnh nhân")]
    [EndpointDescription(
        "Tạo hồ sơ bệnh nhân mới trong hệ thống để phục vụ lập phiếu yêu cầu máu và lưu lịch sử miễn dịch huyết học.\n\n" +
        "**Quy tắc nghiệp vụ:**\n" +
        "- Mã hồ sơ bệnh nhân (`patientCode`) phải là duy nhất (không phân biệt chữ hoa/thường).\n" +
        "- Nhóm máu khẳng định chỉ được cập nhật bởi phòng xét nghiệm miễn dịch huyết học.\n\n" +
        "**Yêu cầu quyền truy cập:** **BLOOD_REQUEST_EDIT**.\n\n" +
        "**HTTP Response:**\n" +
        "- 201 Created: Tạo hồ sơ bệnh nhân thành công.\n" +
        "- 400 BadRequest: Dữ liệu đầu vào không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền BLOOD_REQUEST_EDIT.\n" +
        "- 409 Conflict: Mã hồ sơ bệnh nhân đã tồn tại.")]
    [ProducesResponseType(typeof(PatientDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreatePatient([FromBody] CreatePatientRequest request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _patientsService.CreatePatientAsync(request, userId, ipAddress);
        return CreatedAtAction(nameof(GetPatientById), new { id = result.PatientId }, result);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("BLOOD_REQUEST_EDIT")]
    [EndpointSummary("Cập nhật thông tin hành chính hồ sơ bệnh nhân")]
    [EndpointDescription(
        "Cập nhật họ tên, ngày sinh, giới tính, cờ kháng thể bất thường và ghi chú tiền sử của bệnh nhân.\n\n" +
        "**Yêu cầu quyền truy cập:** **BLOOD_REQUEST_EDIT**.\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Cập nhật thành công.\n" +
        "- 400 BadRequest: Dữ liệu không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền BLOOD_REQUEST_EDIT.\n" +
        "- 404 NotFound: Không tìm thấy hồ sơ bệnh nhân.")]
    [ProducesResponseType(typeof(PatientDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdatePatient([FromRoute] Guid id, [FromBody] UpdatePatientRequest request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _patientsService.UpdatePatientAsync(id, request, userId, ipAddress);
        return Ok(result);
    }
}
