using HuyetMach175.Modules.Clinical.DTOs.BloodHandovers;
using HuyetMach175.Modules.Clinical.DTOs.Common;

namespace HuyetMach175.Modules.Clinical.Services;

public interface IBloodHandoversService
{
    Task<HandoverSessionDto> CreateHandoverSessionAsync(CreateHandoverSessionRequest request, Guid userId, string? ipAddress);
    Task<HandoverSessionDto> OpenHandoverBatchAsync(OpenHandoverBatchRequest request, Guid userId, string? ipAddress);
    Task<HandoverSessionDto> ScanBagForDispatchAsync(Guid sessionId, ScanBagForDispatchRequest request, Guid userId, string? ipAddress);
    Task<HandoverSessionDto> DispatchHandoverBatchAsync(Guid sessionId, DispatchHandoverBatchRequest? request, Guid userId, string? ipAddress);
    Task<HandoverSessionDto> GetHandoverBatchByCodeAsync(string batchCode, Guid userId);
    Task<HandoverSessionDto> ConfirmReceiveHandoverBatchAsync(string batchCode, ConfirmReceiveHandoverBatchRequest? request, Guid userId, string? ipAddress);
    Task<List<ReservedHandoverRequestDto>> GetReservedRequestsForHandoverAsync(string? search, string? urgencyLevel);
    Task<PagedResult<IssuedHandoverBagDto>> GetIssuedHandoverBagsAsync(IssuedHandoverBagFilterDto filter);
    Task<List<HandoverSessionDto>> GetPendingHandoverSessionsAsync(PendingHandoverSessionFilterDto filter, Guid userId);
    Task<HandoverSessionDto> GetHandoverSessionByIdAsync(Guid sessionId, Guid userId);
    Task<HandoverSessionDto> ConfirmHandoverSessionAsync(Guid sessionId, ConfirmHandoverSessionRequest request, Guid userId, string? ipAddress);
    Task<HandoverSessionDto> CancelHandoverSessionAsync(Guid sessionId, CancelHandoverSessionRequest? request, Guid userId, string? ipAddress);
    Task<TransfusionScanDto> ScanBloodBagForTransfusionAsync(string barcode, Guid userId);
    Task<ConfirmTransfusionResponse> ConfirmTransfusionAsync(ConfirmTransfusionRequest request, Guid userId, string? ipAddress);
}
