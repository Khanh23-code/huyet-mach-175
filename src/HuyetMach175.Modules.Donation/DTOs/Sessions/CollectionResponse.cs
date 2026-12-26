using System.Text.Json.Serialization;

namespace HuyetMach175.Modules.Donation.DTOs.Sessions;

public class CollectionResponse
{
    [JsonPropertyName("sessionId")]
    public Guid SessionId { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("actualVolumeMl")]
    public int? ActualVolumeMl { get; set; }

    [JsonPropertyName("completedAt")]
    public DateTime CompletedAt { get; set; }

    [JsonPropertyName("needleInAt")]
    public DateTime? NeedleInAt { get; set; }

    [JsonPropertyName("needleOutAt")]
    public DateTime? NeedleOutAt { get; set; }

    [JsonPropertyName("collectionDurationSeconds")]
    public int? CollectionDurationSeconds { get; set; }

    [JsonPropertyName("isSlowCollectionWarning")]
    public bool IsSlowCollectionWarning { get; set; }

    [JsonPropertyName("bloodBagId")]
    public string? BloodBagId { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}