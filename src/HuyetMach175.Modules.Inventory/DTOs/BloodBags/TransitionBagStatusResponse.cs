using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Inventory.DTOs.BloodBags;

public class TransitionBagStatusResponse
{
    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [JsonPropertyName("previousStatus")]
    public string PreviousStatus { get; set; } = string.Empty;

    [JsonPropertyName("previousStatusLabel")]
    public string PreviousStatusLabel { get; set; } = string.Empty;

    [JsonPropertyName("currentStatus")]
    public string CurrentStatus { get; set; } = string.Empty;

    [JsonPropertyName("currentStatusLabel")]
    public string CurrentStatusLabel { get; set; } = string.Empty;

    [JsonPropertyName("locationZone")]
    public StorageZone? LocationZone { get; set; }

    [JsonPropertyName("requiresZoneRelocation")]
    public bool RequiresZoneRelocation { get; set; }

    [JsonPropertyName("storageLocation")]
    public StorageLocationSummaryDto? StorageLocation { get; set; }

    [JsonPropertyName("updatedAt")]
    public DateTime UpdatedAt { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}

