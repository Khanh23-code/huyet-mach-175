using HuyetMach175.Modules.Clinical.DTOs.Common;
using HuyetMach175.Modules.Clinical.DTOs.Crossmatch;

namespace HuyetMach175.Modules.Clinical.Services;

public interface ICrossmatchService
{
    Task<PagedResult<CrossmatchQueueItemDto>> GetQueueAsync(CrossmatchQueueFilterDto filter);
    Task<CrossmatchWorkspaceDto> GetWorkspaceAsync(Guid requestId);
    Task<PatientBloodSampleDto> ReceiveSampleAsync(CreatePatientSampleRequest request, Guid userId, string? ipAddress);
    Task<PatientImmunohematologyTestDto> RecordImmunohematologyTestAsync(RecordImmunohematologyTestRequest request, Guid userId, string? ipAddress);
    Task<CrossmatchTestDto> RecordCrossmatchTestAsync(RecordCrossmatchTestRequest request, Guid userId, string? ipAddress);
}
