using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Inventory.DTOs.StorageLocations;

public class StorageLocationDto
{
    [JsonPropertyName("locationId")]
    public Guid LocationId { get; set; }

    [JsonPropertyName("refrigeratorName")]
    public string RefrigeratorName { get; set; } = string.Empty;

    [JsonPropertyName("shelfNumber")]
    public string ShelfNumber { get; set; } = string.Empty;

    [JsonPropertyName("targetTemperature")]
    public decimal TargetTemperature { get; set; }

    [JsonPropertyName("zone")]
    public StorageZone Zone { get; set; }

    [JsonPropertyName("maxCapacity")]
    public int? MaxCapacity { get; set; }

    [JsonPropertyName("isFull")]
    public bool IsFull { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }

    [JsonPropertyName("currentBagsCount")]
    public int CurrentBagsCount { get; set; }

    [JsonPropertyName("expiringSoonBagsCount")]
    public int ExpiringSoonBagsCount { get; set; }

    [JsonPropertyName("latestRecordedTemperature")]
    public decimal? LatestRecordedTemperature { get; set; }

    [JsonPropertyName("latestRecordedAt")]
    public DateTime? LatestRecordedAt { get; set; }

    [JsonPropertyName("latestTempOutOfRange")]
    public bool LatestTempOutOfRange { get; set; }

    [JsonPropertyName("hasOpenExcursion")]
    public bool HasOpenExcursion { get; set; }
}
