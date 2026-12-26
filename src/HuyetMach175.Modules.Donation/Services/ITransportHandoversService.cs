using HuyetMach175.Modules.Donation.DTOs.TransportHandovers;

namespace HuyetMach175.Modules.Donation.Services;

public interface ITransportHandoversService
{
    Task<List<EligibleTransportSessionDto>> GetEligibleSessionsAsync(Guid? campaignId, DateOnly? date);
    Task<List<TransportHandoverDto>> GetHandoversAsync(Guid? campaignId, string? status, DateOnly? date);
    Task<TransportHandoverDto> CreateHandoverAsync(CreateTransportHandoverRequest request, Guid userId);
    Task<TransportHandoverDto> ReceiveHandoverAsync(Guid handoverId, ReceiveTransportHandoverRequest request, Guid userId);
}
