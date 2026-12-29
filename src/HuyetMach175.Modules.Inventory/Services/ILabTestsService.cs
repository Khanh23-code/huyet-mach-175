using HuyetMach175.Modules.Inventory.DTOs.Common;
using HuyetMach175.Modules.Inventory.DTOs.LabTests;

namespace HuyetMach175.Modules.Inventory.Services;

public interface ILabTestsService
{
    Task<PagedResult<LabTestQueueItemDto>> GetLabTestQueueAsync(LabTestQueueFilterDto filter);
    Task<PagedResult<LabTestResultDto>> GetPendingApprovalTestsAsync(LabTestQueueFilterDto filter);
    Task<LabTestResultDto> RecordLabTestAsync(RecordLabTestRequest request, Guid userId, string? ipAddress);
    Task<LabTestResultDto> ApproveLabTestAsync(Guid testId, ApproveLabTestRequest request, Guid approverId, string? ipAddress);
    Task<LabTestResultDto> GetLabTestByBagIdentifierAsync(string identifier);
}
