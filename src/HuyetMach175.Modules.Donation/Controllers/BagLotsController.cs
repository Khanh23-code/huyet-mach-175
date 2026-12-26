using HuyetMach175.Modules.Donation.DTOs.BagLots;
using HuyetMach175.Modules.Donation.Services;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Donation.Controllers;

[ApiController]
[Route("api/bag-lots")]
[Authorize]
[Tags("Donation.BagLots")]
public class BagLotsController : ControllerBase
{
    private readonly IBagLotsService _bagLotsService;

    public BagLotsController(IBagLotsService bagLotsService)
    {
        _bagLotsService = bagLotsService;
    }

    [HttpGet]
    [HasPermission("SESSION_VIEW,INVENTORY_VIEW")]
    [EndpointSummary("Lấy danh sách lô túi lấy máu (Bag Lots)")]
    [ProducesResponseType(typeof(List<BagLotDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBagLots(
        [FromQuery] bool? activeOnly = null,
        [FromQuery] bool includeExpired = false,
        [FromQuery] string? search = null)
    {
        var result = await _bagLotsService.GetBagLotsAsync(activeOnly, includeExpired, search);
        return Ok(result);
    }

    [HttpPost]
    [HasPermission("SESSION_EDIT,INVENTORY_EDIT")]
    [EndpointSummary("Khai báo lô túi lấy máu mới")]
    [ProducesResponseType(typeof(BagLotDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateBagLot([FromBody] CreateBagLotRequest request)
    {
        var result = await _bagLotsService.CreateBagLotAsync(request, User.GetUserId());
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPatch("{id:guid}/status")]
    [HasPermission("SESSION_EDIT,INVENTORY_EDIT")]
    [EndpointSummary("Tạm ngưng hoặc kích hoạt lại lô túi lấy máu")]
    [ProducesResponseType(typeof(BagLotDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStatus([FromRoute] Guid id, [FromBody] UpdateBagLotStatusRequest request)
    {
        var result = await _bagLotsService.UpdateBagLotStatusAsync(id, request, User.GetUserId());
        return Ok(result);
    }
}
