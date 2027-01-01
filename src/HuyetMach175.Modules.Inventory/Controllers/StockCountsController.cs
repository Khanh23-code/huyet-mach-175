using HuyetMach175.Modules.Inventory.DTOs.Common;
using HuyetMach175.Modules.Inventory.DTOs.StockCounts;
using HuyetMach175.Modules.Inventory.Services;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Inventory.Controllers;

[ApiController]
[Route("api/inventory/stock-counts")]
[Authorize]
[Tags("Inventory.StockCounts")]
public class StockCountsController : ControllerBase
{
    private readonly IStockCountsService _stockCountsService;

    public StockCountsController(IStockCountsService stockCountsService)
    {
        _stockCountsService = stockCountsService;
    }

    [HttpGet]
    [HasPermission("INVENTORY_VIEW")]
    [EndpointSummary("Lấy danh sách lịch sử các phiên kiểm kê tồn kho")]
    [ProducesResponseType(typeof(PagedResult<StockCountSessionSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSessions(
        [FromQuery] Guid? locationId,
        [FromQuery] string? status,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _stockCountsService.GetSessionsAsync(locationId, status, pageNumber, pageSize);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [HasPermission("INVENTORY_VIEW")]
    [EndpointSummary("Xem chi tiết một phiên kiểm kê tồn kho và danh sách từng túi đối soát")]
    [ProducesResponseType(typeof(StockCountSessionDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSessionById([FromRoute] Guid id)
    {
        var result = await _stockCountsService.GetSessionByIdAsync(id);
        return Ok(result);
    }

    [HttpPost]
    [HasPermission("INVENTORY_EDIT")]
    [EndpointSummary("Mở phiên kiểm kê tồn kho mới (theo tủ cụ thể hoặc toàn kho)")]
    [ProducesResponseType(typeof(StockCountSessionDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateSession([FromBody] CreateStockCountSessionRequest request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _stockCountsService.CreateSessionAsync(request, userId, ipAddress);
        return CreatedAtAction(nameof(GetSessionById), new { id = result.StockCountId }, result);
    }

    [HttpPost("{id:guid}/scan")]
    [HasPermission("INVENTORY_EDIT")]
    [EndpointSummary("Quét mã vạch túi máu để đối soát trong phiên kiểm kê đang mở")]
    [ProducesResponseType(typeof(ScanStockCountResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ScanBarcode([FromRoute] Guid id, [FromBody] ScanStockCountBarcodeRequest request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _stockCountsService.ScanBarcodeAsync(id, request, userId, ipAddress);
        return Ok(result);
    }

    [HttpDelete("{id:guid}/items/{itemId:guid}")]
    [HasPermission("INVENTORY_EDIT")]
    [EndpointSummary("Xóa dòng quét nhầm (Ngoài danh sách / Cất nhầm tủ) khỏi phiên kiểm kê đang mở")]
    [ProducesResponseType(typeof(StockCountSessionDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveUnexpectedItem([FromRoute] Guid id, [FromRoute] Guid itemId)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _stockCountsService.RemoveUnexpectedItemAsync(id, itemId, userId, ipAddress);
        return Ok(result);
    }

    [HttpPost("{id:guid}/complete")]
    [HasPermission("INVENTORY_EDIT")]
    [EndpointSummary("Chốt và lưu vĩnh viễn biên bản kiểm kê tồn kho")]
    [ProducesResponseType(typeof(StockCountSessionDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CompleteSession([FromRoute] Guid id, [FromBody] CloseStockCountSessionRequest? request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _stockCountsService.CompleteSessionAsync(id, request ?? new CloseStockCountSessionRequest(), userId, ipAddress);
        return Ok(result);
    }

    [HttpPost("{id:guid}/cancel")]
    [HasPermission("INVENTORY_EDIT")]
    [EndpointSummary("Hủy phiên kiểm kê đang mở")]
    [ProducesResponseType(typeof(StockCountSessionDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelSession([FromRoute] Guid id, [FromBody] CloseStockCountSessionRequest? request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _stockCountsService.CancelSessionAsync(id, request ?? new CloseStockCountSessionRequest(), userId, ipAddress);
        return Ok(result);
    }
}
