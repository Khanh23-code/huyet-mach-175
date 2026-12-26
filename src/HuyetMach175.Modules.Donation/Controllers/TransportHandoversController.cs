using HuyetMach175.Modules.Donation.DTOs.TransportHandovers;
using HuyetMach175.Modules.Donation.Services;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Donation.Controllers;

[ApiController]
[Route("api/transport-handovers")]
[Authorize]
[Tags("Donation.TransportHandovers")]
public class TransportHandoversController : ControllerBase
{
    private readonly ITransportHandoversService _service;

    public TransportHandoversController(ITransportHandoversService service)
    {
        _service = service;
    }

    [HttpGet("eligible-sessions")]
    [HasPermission("SESSION_VIEW")]
    [EndpointSummary("Danh sách túi máu đã thu gom sẵn sàng đóng thùng vận chuyển (Bước 1.8)")]
    [ProducesResponseType(typeof(List<EligibleTransportSessionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEligibleSessions([FromQuery] Guid? campaignId = null, [FromQuery] DateOnly? date = null)
    {
        var result = await _service.GetEligibleSessionsAsync(campaignId, date);
        return Ok(result);
    }

    [HttpGet]
    [HasPermission("SESSION_VIEW,INVENTORY_VIEW")]
    [EndpointSummary("Danh sách biên bản đóng thùng vận chuyển từ điểm hiến về BBNK")]
    [ProducesResponseType(typeof(List<TransportHandoverDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHandovers(
        [FromQuery] Guid? campaignId = null,
        [FromQuery] string? status = null,
        [FromQuery] DateOnly? date = null)
    {
        var result = await _service.GetHandoversAsync(campaignId, status, date);
        return Ok(result);
    }

    [HttpPost]
    [HasPermission("SESSION_EDIT")]
    [EndpointSummary("Đóng thùng và lập biên bản bàn giao vận chuyển (TRP-...)")]
    [ProducesResponseType(typeof(TransportHandoverDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateHandover([FromBody] CreateTransportHandoverRequest request)
    {
        var result = await _service.CreateHandoverAsync(request, User.GetUserId());
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("{id:guid}/receive")]
    [HasPermission("INVENTORY_EDIT")]
    [EndpointSummary("BBNK xác nhận tiếp nhận thùng vận chuyển từ điểm hiến")]
    [ProducesResponseType(typeof(TransportHandoverDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ReceiveHandover([FromRoute] Guid id, [FromBody] ReceiveTransportHandoverRequest request)
    {
        var result = await _service.ReceiveHandoverAsync(id, request, User.GetUserId());
        return Ok(result);
    }
}
