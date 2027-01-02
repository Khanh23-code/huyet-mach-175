using HuyetMach175.Modules.Clinical.DTOs.Common;
using HuyetMach175.Modules.Clinical.DTOs.Crossmatch;
using HuyetMach175.Modules.Clinical.Services;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Clinical.Controllers;

[ApiController]
[Route("api/crossmatch")]
[Authorize]
[Tags("Clinical.Crossmatch")]
public class CrossmatchController : ControllerBase
{
    private readonly ICrossmatchService _crossmatchService;

    public CrossmatchController(ICrossmatchService crossmatchService)
    {
        _crossmatchService = crossmatchService;
    }

    [HttpGet("queue")]
    [HasPermission("LAB_VIEW,BLOOD_REQUEST_APPROVE")]
    [EndpointSummary("Hàng chờ xét nghiệm hòa hợp tiền truyền máu và truy đuổi hồi cứu")]
    [EndpointDescription(
        "Lấy danh sách phiếu yêu cầu máu cần thực hiện tiếp nhận mẫu, định nhóm 2 phương pháp, phản ứng chéo 3 môi trường hoặc truy đuổi hòa hợp hồi cứu.\n\n" +
        "**Bộ lọc:**\n" +
        "- `mode`: `active` (phiếu đang chờ/sẵn sàng), `retrospective` (phiếu Khẩn/Tối khẩn cần bổ sung hòa hợp hồi cứu), `all`.\n" +
        "- `search`: Tìm theo mã phiếu, mã bệnh nhân hoặc họ tên bệnh nhân.\n\n" +
        "**Yêu cầu quyền truy cập:** **LAB_VIEW** hoặc **BLOOD_REQUEST_APPROVE**.\n\n" +
        "**HTTP Response:** 200 OK, 400 BadRequest, 401 Unauthorized, 403 Forbidden.")]
    [ProducesResponseType(typeof(PagedResult<CrossmatchQueueItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetQueue([FromQuery] CrossmatchQueueFilterDto filter)
    {
        var result = await _crossmatchService.GetQueueAsync(filter);
        return Ok(result);
    }

    [HttpGet("requests/{requestId:guid}")]
    [HasPermission("LAB_VIEW,BLOOD_REQUEST_APPROVE")]
    [EndpointSummary("Xem không gian làm việc hòa hợp tiền truyền máu của một phiếu yêu cầu")]
    [EndpointDescription(
        "Trả về toàn bộ thông tin phiếu yêu cầu, hồ sơ bệnh nhân, danh sách ống mẫu còn hiệu lực, lịch sử định nhóm/KTBT và trạng thái phản ứng chéo 3 môi trường của từng túi giữ chỗ/đã xuất.\n\n" +
        "**Yêu cầu quyền truy cập:** **LAB_VIEW** hoặc **BLOOD_REQUEST_APPROVE**.\n\n" +
        "**HTTP Response:** 200 OK, 400 BadRequest, 401 Unauthorized, 403 Forbidden, 404 NotFound.")]
    [ProducesResponseType(typeof(CrossmatchWorkspaceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetWorkspace([FromRoute] Guid requestId)
    {
        var result = await _crossmatchService.GetWorkspaceAsync(requestId);
        return Ok(result);
    }

    [HttpPost("samples")]
    [HasPermission("LAB_EDIT")]
    [EndpointSummary("Tiếp nhận ống mẫu máu bệnh nhân tại phòng xét nghiệm")]
    [EndpointDescription(
        "Ghi nhận ống mẫu máu bệnh nhân do khoa lâm sàng gửi xuống, tự tính hạn hiệu lực 72 giờ nếu có tiền sử truyền máu/mang thai trong 3 tháng gần đây và mốc lưu mẫu 7 ngày.\n\n" +
        "**Yêu cầu quyền truy cập:** **LAB_EDIT** (KTV Xét nghiệm).\n\n" +
        "**HTTP Response:** 201 Created, 400 BadRequest, 401 Unauthorized, 403 Forbidden, 404 NotFound.")]
    [ProducesResponseType(typeof(PatientBloodSampleDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReceiveSample([FromBody] CreatePatientSampleRequest request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _crossmatchService.ReceiveSampleAsync(request, userId, ipAddress);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("immunohematology")]
    [HasPermission("LAB_EDIT")]
    [EndpointSummary("Ghi nhận định nhóm máu 2 phương pháp & sàng lọc kháng thể bất thường cho bệnh nhân")]
    [EndpointDescription(
        "Kiểm tra khớp phương pháp hồng cầu mẫu và huyết thanh mẫu, sàng lọc kháng thể bất thường và đối chiếu nhóm máu lịch sử trên hồ sơ bệnh nhân. Nếu bất đồng với lịch sử, hệ thống chặn cứng và gửi cảnh báo đỏ.\n\n" +
        "**Yêu cầu quyền truy cập:** **LAB_EDIT** (KTV Xét nghiệm).\n\n" +
        "**HTTP Response:** 201 Created, 400 BadRequest, 401 Unauthorized, 403 Forbidden, 404 NotFound.")]
    [ProducesResponseType(typeof(PatientImmunohematologyTestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RecordImmunohematologyTest([FromBody] RecordImmunohematologyTestRequest request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _crossmatchService.RecordImmunohematologyTestAsync(request, userId, ipAddress);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("tests")]
    [HasPermission("LAB_EDIT")]
    [EndpointSummary("Ghi nhận hoặc cập nhật kết quả phản ứng chéo 3 môi trường")]
    [EndpointDescription(
        "Nhập kết quả phản ứng chéo pha nước muối 22°C, ủ 37°C, kháng globulin (AHG/Gelcard) và ống tự chứng cho túi máu giữ chỗ hoặc đã xuất kho (hồi cứu). Tự động bắn cảnh báo khẩn cấp hộp đỏ nếu kết quả hồi cứu không hòa hợp.\n\n" +
        "**Yêu cầu quyền truy cập:** **LAB_EDIT** (KTV Xét nghiệm).\n\n" +
        "**HTTP Response:** 200 OK, 400 BadRequest, 401 Unauthorized, 403 Forbidden, 404 NotFound.")]
    [ProducesResponseType(typeof(CrossmatchTestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RecordCrossmatchTest([FromBody] RecordCrossmatchTestRequest request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _crossmatchService.RecordCrossmatchTestAsync(request, userId, ipAddress);
        return Ok(result);
    }
}
