using HuyetMach175.Modules.Inventory.DTOs.Common;
using HuyetMach175.Modules.Inventory.DTOs.StockCounts;

namespace HuyetMach175.Modules.Inventory.Services;

public interface IStockCountsService
{
    Task<PagedResult<StockCountSessionSummaryDto>> GetSessionsAsync(Guid? locationId, string? status, int pageNumber, int pageSize);
    Task<StockCountSessionDetailDto> GetSessionByIdAsync(Guid stockCountId);
    Task<StockCountSessionDetailDto> CreateSessionAsync(CreateStockCountSessionRequest request, Guid userId, string? ipAddress);
    Task<ScanStockCountResultDto> ScanBarcodeAsync(Guid stockCountId, ScanStockCountBarcodeRequest request, Guid userId, string? ipAddress);
    Task<StockCountSessionDetailDto> RemoveUnexpectedItemAsync(Guid stockCountId, Guid itemId, Guid userId, string? ipAddress);
    Task<StockCountSessionDetailDto> CompleteSessionAsync(Guid stockCountId, CloseStockCountSessionRequest request, Guid userId, string? ipAddress);
    Task<StockCountSessionDetailDto> CancelSessionAsync(Guid stockCountId, CloseStockCountSessionRequest request, Guid userId, string? ipAddress);
}
