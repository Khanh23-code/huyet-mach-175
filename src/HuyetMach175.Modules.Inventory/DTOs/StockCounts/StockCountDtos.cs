using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Inventory.DTOs.StockCounts;

public class CreateStockCountSessionRequest
{
    [JsonPropertyName("locationId")]
    public Guid? LocationId { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    [JsonPropertyName("notes")]
    public string? Notes { get; set; }
}

public class ScanStockCountBarcodeRequest
{
    [Required(ErrorMessage = "Mã vạch túi máu là bắt buộc.")]
    [MaxLength(50, ErrorMessage = "Mã vạch tối đa 50 ký tự.")]
    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    [JsonPropertyName("notes")]
    public string? Notes { get; set; }
}

public class CloseStockCountSessionRequest
{
    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    [JsonPropertyName("notes")]
    public string? Notes { get; set; }
}

public class StockCountSessionSummaryDto
{
    [JsonPropertyName("stockCountId")] public Guid StockCountId { get; set; }
    [JsonPropertyName("sessionCode")] public string SessionCode { get; set; } = string.Empty;
    [JsonPropertyName("locationId")] public Guid? LocationId { get; set; }
    [JsonPropertyName("locationName")] public string LocationName { get; set; } = string.Empty;
    [JsonPropertyName("status")] public StockCountStatus Status { get; set; }
    [JsonPropertyName("expectedBagsCount")] public int ExpectedBagsCount { get; set; }
    [JsonPropertyName("scannedBagsCount")] public int ScannedBagsCount { get; set; }
    [JsonPropertyName("matchedBagsCount")] public int MatchedBagsCount { get; set; }
    [JsonPropertyName("missingBagsCount")] public int MissingBagsCount { get; set; }
    [JsonPropertyName("wrongLocationBagsCount")] public int WrongLocationBagsCount { get; set; }
    [JsonPropertyName("unexpectedBagsCount")] public int UnexpectedBagsCount { get; set; }
    [JsonPropertyName("notes")] public string? Notes { get; set; }
    [JsonPropertyName("startedBy")] public Guid StartedBy { get; set; }
    [JsonPropertyName("startedByName")] public string StartedByName { get; set; } = string.Empty;
    [JsonPropertyName("startedAt")] public DateTime StartedAt { get; set; }
    [JsonPropertyName("completedBy")] public Guid? CompletedBy { get; set; }
    [JsonPropertyName("completedByName")] public string? CompletedByName { get; set; }
    [JsonPropertyName("completedAt")] public DateTime? CompletedAt { get; set; }
}

public class StockCountItemDto
{
    [JsonPropertyName("itemId")] public Guid ItemId { get; set; }
    [JsonPropertyName("bagId")] public Guid? BagId { get; set; }
    [JsonPropertyName("barcode")] public string Barcode { get; set; } = string.Empty;
    [JsonPropertyName("bloodGroup")] public string? BloodGroup { get; set; }
    [JsonPropertyName("componentTypeName")] public string? ComponentTypeName { get; set; }
    [JsonPropertyName("volumeMl")] public int? VolumeMl { get; set; }
    [JsonPropertyName("bagStatus")] public string? BagStatus { get; set; }
    [JsonPropertyName("expectedLocationId")] public Guid? ExpectedLocationId { get; set; }
    [JsonPropertyName("expectedLocationName")] public string? ExpectedLocationName { get; set; }
    [JsonPropertyName("actualLocationId")] public Guid? ActualLocationId { get; set; }
    [JsonPropertyName("actualLocationName")] public string? ActualLocationName { get; set; }
    [JsonPropertyName("matchStatus")] public StockCountItemMatchStatus MatchStatus { get; set; }
    [JsonPropertyName("scannedAt")] public DateTime? ScannedAt { get; set; }
    [JsonPropertyName("scannedByName")] public string? ScannedByName { get; set; }
    [JsonPropertyName("notes")] public string? Notes { get; set; }
}

public class StockCountSessionDetailDto : StockCountSessionSummaryDto
{
    [JsonPropertyName("items")] public List<StockCountItemDto> Items { get; set; } = new();
    [JsonPropertyName("message")] public string? Message { get; set; }
}

public class ScanStockCountResultDto
{
    [JsonPropertyName("scannedItem")] public StockCountItemDto ScannedItem { get; set; } = new();
    [JsonPropertyName("session")] public StockCountSessionDetailDto Session { get; set; } = new();
    [JsonPropertyName("message")] public string Message { get; set; } = string.Empty;
}
