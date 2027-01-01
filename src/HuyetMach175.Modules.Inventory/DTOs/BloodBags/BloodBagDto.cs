using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Inventory.DTOs.BloodBags;

public class BloodBagDto
{
    [JsonPropertyName("bagId")]
    public Guid BagId { get; set; }

    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [JsonPropertyName("parentBagId")]
    public Guid? ParentBagId { get; set; }

    [JsonPropertyName("parentBarcode")]
    public string? ParentBarcode { get; set; }

    [JsonPropertyName("componentTypeId")]
    public Guid ComponentTypeId { get; set; }

    [JsonPropertyName("componentTypeCode")]
    public string ComponentTypeCode { get; set; } = string.Empty;

    [JsonPropertyName("componentTypeName")]
    public string ComponentTypeName { get; set; } = string.Empty;

    [JsonPropertyName("bloodType")]
    public string BloodType { get; set; } = string.Empty;

    [JsonPropertyName("rhFactor")]
    public string RhFactor { get; set; } = string.Empty;

    [JsonPropertyName("bloodGroup")]
    public string BloodGroup { get; set; } = string.Empty;

    [JsonPropertyName("volumeMl")]
    public int VolumeMl { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("storageLocationId")]
    public Guid? StorageLocationId { get; set; }

    [JsonPropertyName("storageLocationName")]
    public string? StorageLocationName { get; set; }

    [JsonPropertyName("locationZone")]
    public StorageZone? LocationZone { get; set; }

    [JsonPropertyName("requiresZoneRelocation")]
    public bool RequiresZoneRelocation { get; set; }

    [JsonPropertyName("blockReasonCode")]
    public string? BlockReasonCode { get; set; }

    [JsonPropertyName("isTtiBlocked")]
    public bool IsTtiBlocked { get; set; }

    [JsonPropertyName("collectedAt")]
    public DateTime CollectedAt { get; set; }

    [JsonPropertyName("expiredAt")]
    public DateTime ExpiredAt { get; set; }

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; }

    [JsonPropertyName("transportHandoverId")]
    public Guid? TransportHandoverId { get; set; }

    [JsonPropertyName("transportHandoverCode")]
    public string? TransportHandoverCode { get; set; }

    [JsonPropertyName("transportBoxCode")]
    public string? TransportBoxCode { get; set; }

    [JsonPropertyName("transportTemperatureMode")]
    public string? TransportTemperatureMode { get; set; }

    [JsonPropertyName("transportDispatchedTemperatureCelsius")]
    public decimal? TransportDispatchedTemperatureCelsius { get; set; }

    [JsonPropertyName("transportDispatchedAt")]
    public DateTime? TransportDispatchedAt { get; set; }
}

