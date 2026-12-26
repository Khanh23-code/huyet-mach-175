using HuyetMach175.Modules.Donation.DTOs.BagLots;

namespace HuyetMach175.Modules.Donation.Services;

public interface IBagLotsService
{
    Task<List<BagLotDto>> GetBagLotsAsync(bool? activeOnly, bool includeExpired, string? search);
    Task<BagLotDto> CreateBagLotAsync(CreateBagLotRequest request, Guid userId);
    Task<BagLotDto> UpdateBagLotStatusAsync(Guid bagLotId, UpdateBagLotStatusRequest request, Guid userId);
}
