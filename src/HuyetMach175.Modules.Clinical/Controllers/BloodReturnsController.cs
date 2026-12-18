using HuyetMach175.Modules.Clinical.DTOs.BloodReturns;
using HuyetMach175.Modules.Clinical.DTOs.Common;
using HuyetMach175.Modules.Clinical.Services;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Clinical.Controllers;

[ApiController]
[Route("api/blood-returns")]
[Authorize]
[Tags("Clinical.BloodReturns")]
public class BloodReturnsController : ControllerBase
{
    private readonly IBloodReturnsService _bloodReturnsService;

    public BloodReturnsController(IBloodReturnsService bloodReturnsService)
    {
        _bloodReturnsService = bloodReturnsService;
    }

    [HttpPost]
    [HasPermission("BLOOD_RETURN_EDIT")]
    [EndpointSummary("Lập phiếu hoàn trả túi máu (đạt hoặc không đạt điều kiện bảo quản)")]
    [EndpointDescription(
        "Lâm sàng lập phiếu hoàn trả cho túi máu đang ở trạng thái `ISSUED` (chưa xác nhận truyền `TRANSFUSED`) và phong tỏa ngay túi máu sang `LOCKED` để chuyển về Ngân hàng máu xử lý.\n\n" +
        "**Quy tắc nghiệp vụ (Transaction):**\n" +
        "- Cho phép lập phiếu kể cả khi túi không đạt một hoặc nhiều điều kiện trong bảng kiểm 4 tiêu chí (`isUnusedFullVolume`, `isBagIntact`, `isLabelClear`, `isStoredUnder30Mins`); các tiêu chí chưa đạt sẽ được gắn cờ cảnh báo để Ngân hàng máu kiểm định hoặc tiêu hủy.\n" +
        "- Túi đã xác nhận truyền máu (`TRANSFUSED`) bị chặn hoàn trả.\n" +
        "- Chỉ người dùng thuộc cùng khoa với phiếu yêu cầu mới được lập phiếu hoàn trả; mỗi lượt phân bổ chỉ có tối đa 1 phiếu hoàn trả hiệu lực (`final_action <> CANCELLED`).\n" +
        "- Tạo bản ghi `blood_returns` với `qualified = false`, `final_action = PENDING_INSPECTION`.\n" +
        "- Chuyển trạng thái túi máu sang `LOCKED` và ghi vết `audit_logs`, `blood_bag_status_logs` (`ISSUED` -> `LOCKED`).\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_RETURN_EDIT** (vai trò CLIN).\n\n" +
        "**HTTP Response:**\n" +
        "- 201 Created: Lập phiếu hoàn trả thành công (kèm `isEligibleForRestockEvaluation` và `warningFlags`).\n" +
        "- 400 BadRequest: Thiếu dữ liệu bảng kiểm, thiếu lý do hoặc túi đã truyền/trạng thái không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền BLOOD_RETURN_EDIT hoặc khác khoa điều trị.\n" +
        "- 404 NotFound: Không tìm thấy lượt phân bổ.\n" +
        "- 409 Conflict: Lượt phân bổ này đang có phiếu hoàn trả hiệu lực trước đó.")]
    [ProducesResponseType(typeof(CreateBloodReturnResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateBloodReturn([FromBody] CreateBloodReturnRequest request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _bloodReturnsService.CreateBloodReturnAsync(request, userId, ipAddress);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("{returnId:guid}/cancel")]
    [HasPermission("BLOOD_RETURN_EDIT")]
    [EndpointSummary("Hủy phiếu hoàn trả lập nhầm khi Ngân hàng máu chưa kiểm định")]
    [EndpointDescription(
        "Lâm sàng hủy phiếu hoàn trả đang ở trạng thái `PENDING_INSPECTION` (chưa được Ngân hàng máu kiểm định) để khôi phục túi máu từ `LOCKED` về lại `ISSUED` tiếp tục sử dụng.\n\n" +
        "**Quy tắc nghiệp vụ (Transaction):**\n" +
        "- Chỉ người dùng thuộc cùng khoa với phiếu yêu cầu mới được hủy phiếu hoàn trả.\n" +
        "- Chỉ hủy được khi phiếu đang `PENDING_INSPECTION` và túi máu đang `LOCKED` (chưa nằm trong biên bản tiêu hủy).\n" +
        "- Cập nhật `blood_returns.final_action = CANCELLED`, khôi phục `blood_bags.status = ISSUED` và ghi vết `audit_logs`, `blood_bag_status_logs` (`LOCKED` -> `ISSUED`).\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_RETURN_EDIT** (vai trò CLIN).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Hủy phiếu hoàn trả và khôi phục túi về `ISSUED` thành công.\n" +
        "- 400 BadRequest: Dữ liệu đầu vào hoặc trạng thái túi không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền BLOOD_RETURN_EDIT hoặc khác khoa điều trị.\n" +
        "- 404 NotFound: Không tìm thấy phiếu hoàn trả.\n" +
        "- 409 Conflict: Phiếu đã hủy hoặc đã được Ngân hàng máu kiểm định trước đó.")]
    [ProducesResponseType(typeof(CancelBloodReturnResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelBloodReturn(Guid returnId, [FromBody] CancelBloodReturnRequest? request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _bloodReturnsService.CancelBloodReturnAsync(returnId, request, userId, ipAddress);
        return Ok(result);
    }

    [HttpGet("pending")]
    [HasPermission("BLOOD_RETURN_VIEW")]
    [EndpointSummary("Lấy danh sách phiếu hoàn trả đang chờ kiểm định")]
    [EndpointDescription(
        "Trả về danh sách các phiếu hoàn trả đang ở trạng thái `PENDING_INSPECTION`, sắp xếp theo thời gian lập phiếu tăng dần (`ProcessedAt ASC`).\n\n" +
        "**Phân quyền phạm vi dữ liệu:**\n" +
        "- Vai trò `BBNK`, `MGT`, `SYS`: Xem được toàn bộ phiếu hoàn trả chờ kiểm định.\n" +
        "- Vai trò `CLIN`: Chỉ xem được các phiếu hoàn trả thuộc khoa của mình.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_RETURN_VIEW**.\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về danh sách phiếu hoàn trả chờ kiểm định phân trang.\n" +
        "- 400 BadRequest: Tham số phân trang không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền BLOOD_RETURN_VIEW.")]
    [ProducesResponseType(typeof(PagedResult<PendingBloodReturnDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetPendingBloodReturns([FromQuery] PendingBloodReturnFilterDto filter)
    {
        var userId = User.GetUserId();
        var result = await _bloodReturnsService.GetPendingBloodReturnsAsync(filter, userId);
        return Ok(result);
    }

    [HttpGet("eligible-bags")]
    [HasPermission("BLOOD_RETURN_VIEW")]
    [EndpointSummary("Lấy danh sách túi máu đủ / không đủ điều kiện hoàn trả trong khoa")]
    [ProducesResponseType(typeof(EligibleReturnBagsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEligibleReturnBags()
    {
        var userId = User.GetUserId();
        var result = await _bloodReturnsService.GetEligibleReturnBagsAsync(userId);
        return Ok(result);
    }

    [HttpGet("scan/{barcode}")]
    [HasPermission("BLOOD_RETURN_APPROVE")]
    [EndpointSummary("Quét barcode tra cứu túi máu hoàn trả tại Ngân hàng máu")]
    [EndpointDescription(
        "Kỹ thuật viên Ngân hàng máu quét barcode túi máu hoàn trả đang ở trạng thái `LOCKED` (`PENDING_INSPECTION`) để tải thông tin thẩm định (mã túi, nhóm máu, thể tích, hạn dùng, vị trí lưu cũ, lý do hoàn trả từ Lâm sàng).\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_RETURN_APPROVE** (vai trò BBNK).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về thông tin kiểm định túi máu hoàn trả.\n" +
        "- 400 BadRequest: Mã vạch trống hoặc túi máu không ở trạng thái `LOCKED`.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền BLOOD_RETURN_APPROVE.\n" +
        "- 404 NotFound: Không tìm thấy túi máu hoặc phiếu hoàn trả.\n" +
        "- 409 Conflict: Phiếu hoàn trả của túi máu này đã được xử lý trước đó.")]
    [ProducesResponseType(typeof(ReturnInspectionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ScanBloodReturnByBarcode(string barcode)
    {
        var userId = User.GetUserId();
        var result = await _bloodReturnsService.ScanBloodReturnByBarcodeAsync(barcode, userId);
        return Ok(result);
    }

    [HttpPost("batches")]
    [HasPermission("BLOOD_RETURN_EDIT")]
    [EndpointSummary("Đóng và xuất lô hoàn trả túi máu từ Lâm sàng (Bước 1 - Clin)")]
    [EndpointDescription(
        "Điều dưỡng tại khoa lâm sàng chọn khoa hoàn trả, nhập lý do cho từng túi và quét từng barcode túi máu (`bagCode`) bỏ vào thùng hoàn trả.\n\n" +
        "**Quy tắc nghiệp vụ (Transaction):**\n" +
        "- Kiểm tra toàn bộ túi phải thuộc khoa lâm sàng đang chọn, đang ở trạng thái `ISSUED` (chưa `TRANSFUSED`) và chưa có phiếu hoàn trả hiệu lực.\n" +
        "- Tạo bản ghi header `BloodReturnBatch` với mã `BatchCode` (`LOT-RT-yyyyMMdd-XXXX`) ở trạng thái `DISPATCHED`, liên kết các bản ghi `BloodReturn` (`PENDING_INSPECTION`).\n" +
        "- Phong tỏa toàn bộ túi trong lô sang trạng thái `LOCKED` và ghi vết `audit_logs`, `blood_bag_status_logs`.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_RETURN_EDIT** (vai trò CLIN).")]
    [ProducesResponseType(typeof(ReturnBatchDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAndDispatchReturnBatch([FromBody] CreateAndDispatchReturnBatchRequest request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _bloodReturnsService.CreateAndDispatchReturnBatchAsync(request, userId, ipAddress);
        return CreatedAtAction(nameof(GetReturnBatchByCode), new { batchCode = result.BatchCode }, result);
    }

    [HttpGet("batches")]
    [HasPermission("BLOOD_RETURN_VIEW")]
    [EndpointSummary("Lấy danh sách lô hoàn trả máu (phân trang & lọc)")]
    [EndpointDescription(
        "Trả về danh sách các lô hoàn trả máu (`BloodReturnBatch`), hỗ trợ lọc theo trạng thái (`DISPATCHED`, `RECEIVED_AT_BBNK`, `COMPLETED`, `CANCELLED`) và tìm kiếm theo mã lô/barcode.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_RETURN_VIEW**.")]
    [ProducesResponseType(typeof(PagedResult<ReturnBatchDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetReturnBatches([FromQuery] ReturnBatchFilterDto filter)
    {
        var userId = User.GetUserId();
        var result = await _bloodReturnsService.GetReturnBatchesAsync(filter, userId);
        return Ok(result);
    }

    [HttpGet("batches/{batchCode}")]
    [HasPermission("BLOOD_RETURN_VIEW")]
    [EndpointSummary("Tra cứu lô hoàn trả theo mã barcode lô (Bước 2 - BBNK quét lô)")]
    [EndpointDescription(
        "Kỹ thuật viên kho máu (hoặc điều dưỡng khoa) quét `batchCode` (`LOT-RT-...`) để tải thông tin lô hoàn trả và toàn bộ danh sách túi bên trong.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_RETURN_VIEW**.")]
    [ProducesResponseType(typeof(ReturnBatchDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetReturnBatchByCode(string batchCode)
    {
        var userId = User.GetUserId();
        var result = await _bloodReturnsService.GetReturnBatchByCodeAsync(batchCode, userId);
        return Ok(result);
    }

    [HttpPost("batches/{batchCode}/receive")]
    [HasPermission("BLOOD_RETURN_APPROVE")]
    [EndpointSummary("BBNK xác nhận đã tiếp nhận thùng lô hoàn trả từ Lâm sàng (Bước 2 - BBNK)")]
    [EndpointDescription(
        "KTV Ngân hàng máu xác nhận đã nhận thùng hoàn trả từ khoa Lâm sàng: chuyển trạng thái `BloodReturnBatch` từ `DISPATCHED` sang `RECEIVED_AT_BBNK`, ghi nhận người nhận và thời gian nhận để chốt trách nhiệm bàn giao giữa 2 khoa trước khi kiểm định từng túi.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_RETURN_APPROVE** (vai trò BBNK).")]
    [ProducesResponseType(typeof(ReturnBatchDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ReceiveReturnBatch(string batchCode, [FromBody] ReceiveReturnBatchRequest? request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _bloodReturnsService.ReceiveReturnBatchAsync(batchCode, request, userId, ipAddress);
        return Ok(result);
    }

    [HttpPut("{returnId:guid}/process")]
    [HasPermission("BLOOD_RETURN_APPROVE")]
    [EndpointSummary("Thẩm định tiếp nhận hoàn trả từng túi (Tái nhập kho hoặc Tiêu hủy) (Bước 3 - BBNK)")]
    [EndpointDescription(
        "Ngân hàng máu đánh giá 5 điều kiện bảo quản của túi máu hoàn trả và quyết định `RESTOCK` (tái nhập kho `AVAILABLE`) hoặc `DISCARD` (từ chối tái nhập, giữ `LOCKED` và đưa vào vùng chờ hủy để lập biên bản tiêu hủy).\n\n" +
        "**Quy tắc nghiệp vụ (Transaction):**\n" +
        "- Chỉ xử lý phiếu hoàn trả đang ở `PENDING_INSPECTION` gắn với túi máu đang `LOCKED`; đồng thời chuyển `blood_allocations.status` sang `RETURNED`. Nếu phiếu thuộc một `BloodReturnBatch`, bắt buộc lô phải đang ở trạng thái `RECEIVED_AT_BBNK`.\n" +
        "- Nhánh `RESTOCK`: Bắt buộc túi chưa hết hạn, chế phẩm cho phép tái nhập kho (`AllowRestock = true`), chưa vượt giới hạn số lần tái nhập (`MaxRestockCount`), cả 5 điều kiện bảng kiểm đạt `true`, và `newStorageLocationId` thuộc phân khu `RELEASED` có nhiệt độ mục tiêu phù hợp (`MinTemp`–`MaxTemp`) -> `qualified = true`, `final_action = RESTOCK`, `bag.Status = AVAILABLE`.\n" +
        "- Nhánh `DISCARD`: Không bắt buộc 5 điều kiện đạt `true` -> `qualified = false`, `final_action = DISCARD`, `bag.Status` **giữ nguyên `LOCKED`**, gán `discardReason`, và **bắt buộc** chọn `newStorageLocationId` thuộc phân khu `DISPOSAL_HOLD` để chảy vào luồng lập biên bản tiêu hủy.\n" +
        "- Khi toàn bộ túi trong cùng `BloodReturnBatch` đã kiểm định xong (không còn `PENDING_INSPECTION`), hệ thống tự động chuyển trạng thái lô sang `COMPLETED`.\n" +
        "- Ghi vết đầy đủ `audit_logs` và `blood_bag_status_logs` (`LOCKED` -> `AVAILABLE` hoặc `LOCKED` -> `LOCKED`).\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **BLOOD_RETURN_APPROVE** (vai trò BBNK).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Xử lý phiếu hoàn trả thành công.\n" +
        "- 400 BadRequest: Bảng kiểm/vị trí kho không hợp lệ, túi đã hết hạn khi chọn `RESTOCK`, lô chưa `RECEIVED_AT_BBNK`, hoặc trạng thái túi không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền BLOOD_RETURN_APPROVE.\n" +
        "- 404 NotFound: Không tìm thấy phiếu hoàn trả hoặc vị trí lưu trữ.\n" +
        "- 409 Conflict: Phiếu hoàn trả đã được xử lý trước đó.")]
    [ProducesResponseType(typeof(ProcessBloodReturnResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ProcessBloodReturn(Guid returnId, [FromBody] ProcessBloodReturnRequest request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _bloodReturnsService.ProcessBloodReturnAsync(returnId, request, userId, ipAddress);
        return Ok(result);
    }
}
