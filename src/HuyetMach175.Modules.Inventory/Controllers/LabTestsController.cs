using HuyetMach175.Modules.Inventory.DTOs.Common;
using HuyetMach175.Modules.Inventory.DTOs.LabTests;
using HuyetMach175.Modules.Inventory.Services;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Inventory.Controllers;

[ApiController]
[Route("api/lab-tests")]
[Authorize]
[Tags("Inventory.LabTests")]
public class LabTestsController : ControllerBase
{
    private readonly ILabTestsService _labTestsService;

    public LabTestsController(ILabTestsService labTestsService)
    {
        _labTestsService = labTestsService;
    }

    [HttpGet("queue")]
    [HasPermission("LAB_VIEW")]
    [EndpointSummary("Lấy danh sách hàng chờ xét nghiệm túi máu")]
    [ProducesResponseType(typeof(PagedResult<LabTestQueueItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetLabTestQueue([FromQuery] LabTestQueueFilterDto filter)
    {
        var result = await _labTestsService.GetLabTestQueueAsync(filter);
        return Ok(result);
    }

    [HttpGet("pending-approval")]
    [HasPermission("LAB_VIEW")]
    [EndpointSummary("Lấy danh sách kết quả xét nghiệm chờ Trưởng khoa / KTV trưởng phê duyệt")]
    [ProducesResponseType(typeof(PagedResult<LabTestResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetPendingApprovalTests([FromQuery] LabTestQueueFilterDto filter)
    {
        var result = await _labTestsService.GetPendingApprovalTestsAsync(filter);
        return Ok(result);
    }

    [HttpPost]
    [HasPermission("LAB_EDIT")]
    [EndpointSummary("Ghi nhận kết quả xét nghiệm 5 TTI + 3 NAT, định nhóm ABO 2 phương pháp & Weak D")]
    [ProducesResponseType(typeof(LabTestResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RecordLabTest([FromBody] RecordLabTestRequest request)
    {
        var userId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _labTestsService.RecordLabTestAsync(request, userId, ipAddress);
        return Ok(result);
    }

    [HttpPost("{testId:guid}/approve")]
    [HasPermission("LAB_APPROVE")]
    [EndpointSummary("Trưởng khoa / KTV trưởng phê duyệt kết quả xét nghiệm túi máu (SoD)")]
    [ProducesResponseType(typeof(LabTestResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ApproveLabTest([FromRoute] Guid testId, [FromBody] ApproveLabTestRequest? request)
    {
        var approverId = User.GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _labTestsService.ApproveLabTestAsync(testId, request ?? new ApproveLabTestRequest(), approverId, ipAddress);
        return Ok(result);
    }

    [HttpGet("bag/{identifier}")]
    [HasPermission("LAB_VIEW")]
    [EndpointSummary("Xem chi tiết kết quả xét nghiệm của 1 túi máu")]
    [ProducesResponseType(typeof(LabTestResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLabTestByBagIdentifier([FromRoute] string identifier)
    {
        var result = await _labTestsService.GetLabTestByBagIdentifierAsync(identifier);
        return Ok(result);
    }
}
