using HuyetMach175.Modules.Clinical.DTOs.BloodCoordination;
using HuyetMach175.Modules.Clinical.DTOs.Common;
using HuyetMach175.Modules.Clinical.Services;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Clinical.Controllers;

[ApiController]
[Route("api/blood-coordination")]
[Authorize]
[Tags("Clinical.BloodCoordination")]
public class BloodCoordinationController : ControllerBase
{
    private readonly IBloodCoordinationService _bloodCoordinationService;

    public BloodCoordinationController(IBloodCoordinationService bloodCoordinationService)
    {
        _bloodCoordinationService = bloodCoordinationService;
    }

    [HttpGet("supply-demand")]
    [HasPermission("BLOOD_REQUEST_VIEW")]
    [EndpointSummary("Thống kê Bảng điều phối Cung - Cầu theo loại chế phẩm")]
    [EndpointDescription(
        "So sánh lượng túi máu khả dụng (`AVAILABLE` và chưa hết hạn) trong kho với tổng nhu cầu đang chờ cấp phát (`PENDING`) theo từng nhóm máu `ABO/Rh` cho một loại chế phẩm.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_REQUEST_VIEW** (vai trò BBNK, MGT).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về số liệu cung - cầu của cả 8 nhóm máu và danh sách nhóm máu thiếu hụt (`criticalShortages`).\n" +
        "- 400 BadRequest: `componentTypeId` không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền BLOOD_REQUEST_VIEW.\n" +
        "- 404 NotFound: Loại chế phẩm máu không tồn tại.")]
    [ProducesResponseType(typeof(SupplyDemandResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSupplyDemand([FromQuery] Guid componentTypeId)
    {
        var result = await _bloodCoordinationService.GetSupplyDemandAsync(componentTypeId);
        return Ok(result);
    }

    [HttpGet("queue")]
    [HasPermission("BLOOD_REQUEST_VIEW")]
    [EndpointSummary("Danh sách hàng đợi yêu cầu máu chờ thẩm định & cấp phát")]
    [EndpointDescription(
        "Trả về danh sách các phiếu yêu cầu đang ở trạng thái `PENDING`, mặc định sắp xếp theo thời gian tạo mới nhất (`sortBy = newest`), hỗ trợ đổi sang `oldest` hoặc ưu tiên mức khẩn cấp (`urgency`).\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_REQUEST_VIEW** (vai trò BBNK, MGT).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về danh sách hàng đợi phân trang.\n" +
        "- 400 BadRequest: Tham số lọc hoặc phân trang không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền BLOOD_REQUEST_VIEW.")]
    [ProducesResponseType(typeof(PagedResult<CoordinationQueueItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetCoordinationQueue([FromQuery] BloodCoordinationQueueFilterDto filter)
    {
        var result = await _bloodCoordinationService.GetCoordinationQueueAsync(filter);
        return Ok(result);
    }

    [HttpGet("requests/{requestId:guid}/items/{requestItemId:guid}/available-bags")]
    [HasPermission("BLOOD_REQUEST_APPROVE")]
    [EndpointSummary("Lấy danh sách túi máu khả dụng để giữ chỗ cho dòng y lệnh")]
    [EndpointDescription(
        "Truy vấn các túi máu khả dụng (`AVAILABLE`, chưa hết hạn, chưa bị giữ chỗ) khớp loại chế phẩm của dòng y lệnh và nhóm máu người bệnh.\n\n" +
        "**Quy tắc nghiệp vụ:**\n" +
        "- `includeCompatible = false` (mặc định): Chỉ lấy túi trùng khớp chính xác `ABO/Rh`.\n" +
        "- `includeCompatible = true`: Bao gồm cả các túi nhóm máu hòa hợp an toàn theo loại chế phẩm (`WB/PRBC` theo quy tắc hồng cầu, `FFP` theo quy tắc huyết tương, `PLT` theo quy tắc tiểu cầu), luôn ưu tiên hiển thị túi trùng nhóm tuyệt đối lên đầu rồi đến hạn dùng gần nhất (`FEFO`).\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_REQUEST_APPROVE** (vai trò BBNK).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về danh sách túi máu khả dụng.\n" +
        "- 400 BadRequest: Tham số hoặc trạng thái phiếu không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền BLOOD_REQUEST_APPROVE.\n" +
        "- 404 NotFound: Không tìm thấy phiếu hoặc dòng y lệnh.")]
    [ProducesResponseType(typeof(List<AvailableBloodBagDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAvailableBagsForItem(
        Guid requestId,
        Guid requestItemId,
        [FromQuery] bool includeCompatible = false,
        [FromQuery] bool allowEmergencyRhOverride = false)
    {
        var result = await _bloodCoordinationService.GetAvailableBagsForItemAsync(requestId, requestItemId, includeCompatible, allowEmergencyRhOverride);
        return Ok(result);
    }

    [HttpPost("requests/{requestId:guid}/items/{requestItemId:guid}/allocate")]
    [HasPermission("BLOOD_REQUEST_APPROVE")]
    [EndpointSummary("Xác nhận giữ chỗ túi máu cho dòng y lệnh")]
    [EndpointDescription(
        "Ngân hàng máu xác nhận giữ chỗ các túi máu đã chọn cho một dòng chế phẩm trong phiếu yêu cầu theo **thể tích (ml)** với bộ ràng buộc 3 tầng.\n\n" +
        "**Quy tắc nghiệp vụ (Transaction):**\n" +
        "- **Đạt chuẩn (90%–115%, riêng PLT 85%–120%):** Cho giữ chỗ ngay; nếu đạt 90%–99% (PLT 85%–99%) có thể gửi `markAsFulfilledWithinTolerance = true` để chốt đủ theo quy cách túi kín.\n" +
        "- **Tầng 1 (Chặn cứng):** Chặn chọn dư nguyên 1 túi vô ích hoặc chọn túi cỡ người lớn (≥ 250 ml) cho yêu cầu nhỏ (≤ 150 ml — nghi ngờ nhi khoa).\n" +
        "- **Tầng 2 (Cảnh báo mềm):** Vượt biên độ chuẩn hoặc giữ chỗ từng phần (< 90%, PLT < 85%) yêu cầu truyền `varianceReason` (tối thiểu 3 ký tự) để lưu Audit Log.\n" +
        "- **Tầng 3 (Ngoại lệ Cấp cứu):** Phiếu `EMERGENCY` được phép vượt Tầng 1 khi gửi `allowEmergencyVolumeOverride = true` kèm `emergencyVolumeOverrideReason` (tối thiểu 5 ký tự).\n" +
        "- Chuyển trạng thái túi máu sang `RESERVED`, tạo bản ghi `blood_allocations` (`RESERVED`), cộng dồn `allocated_volume_ml` & `allocated_units`. Khi toàn bộ dòng y lệnh đạt chuẩn, phiếu chuyển sang `READY`.\n" +
        "- Ghi vết đầy đủ thể tích (`ml`) vào `audit_logs` và `blood_bag_status_logs`.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_REQUEST_APPROVE** (vai trò BBNK).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Giữ chỗ thành công, trả về kết quả giữ chỗ và trạng thái mới của phiếu.\n" +
        "- 400 BadRequest: Dữ liệu hoặc trạng thái túi/phiếu không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền BLOOD_REQUEST_APPROVE.\n" +
        "- 404 NotFound: Không tìm thấy phiếu, dòng y lệnh hoặc túi máu.\n" +
        "- 409 Conflict: Một hoặc nhiều túi máu đã được giữ chỗ/cấp phát trước đó.")]
    [ProducesResponseType(typeof(AllocateBloodBagsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AllocateBags(Guid requestId, Guid requestItemId, [FromBody] AllocateBloodBagsRequest request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _bloodCoordinationService.AllocateBagsAsync(requestId, requestItemId, request, userId, ipAddress);
        return Ok(result);
    }
}
