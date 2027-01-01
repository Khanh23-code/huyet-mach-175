using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Inventory.DTOs.StorageLocations;

public class RecordStorageTemperatureRequest
{
    [Required(ErrorMessage = "Nhiệt độ đo thực tế là bắt buộc.")]
    [Range(-80, 50, ErrorMessage = "Nhiệt độ đo phải nằm trong khoảng -80°C đến 50°C.")]
    [JsonPropertyName("recordedTemperature")]
    public decimal RecordedTemperature { get; set; }

    [JsonPropertyName("recordedAt")]
    public DateTime? RecordedAt { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    [JsonPropertyName("notes")]
    public string? Notes { get; set; }
}

public class StorageTemperatureLogDto
{
    [JsonPropertyName("logId")] public Guid LogId { get; set; }
    [JsonPropertyName("locationId")] public Guid LocationId { get; set; }
    [JsonPropertyName("locationName")] public string LocationName { get; set; } = string.Empty;
    [JsonPropertyName("targetTemperature")] public decimal TargetTemperature { get; set; }
    [JsonPropertyName("recordedTemperature")] public decimal RecordedTemperature { get; set; }
    [JsonPropertyName("isOutOfRange")] public bool IsOutOfRange { get; set; }
    [JsonPropertyName("allowedRangeLabel")] public string AllowedRangeLabel { get; set; } = string.Empty;
    [JsonPropertyName("recordedBy")] public Guid RecordedBy { get; set; }
    [JsonPropertyName("recordedByName")] public string RecordedByName { get; set; } = string.Empty;
    [JsonPropertyName("recordedAt")] public DateTime RecordedAt { get; set; }
    [JsonPropertyName("notes")] public string? Notes { get; set; }
}

public class QuarantineExcursionRequest
{
    [Required(ErrorMessage = "Nhiệt độ đo lúc phát hiện sự cố là bắt buộc.")]
    [Range(-80, 50, ErrorMessage = "Nhiệt độ đo phải nằm trong khoảng -80°C đến 50°C.")]
    [JsonPropertyName("observedTemperature")]
    public decimal ObservedTemperature { get; set; }

    [Required(ErrorMessage = "Thời điểm bắt đầu sự cố là bắt buộc.")]
    [JsonPropertyName("startedAt")]
    public DateTime StartedAt { get; set; }

    [Required(ErrorMessage = "Mô tả nguyên nhân sự cố là bắt buộc.")]
    [MaxLength(500, ErrorMessage = "Mô tả nguyên nhân tối đa 500 ký tự.")]
    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;
}

public class ResolveColdChainIncidentRequest
{
    [Required(ErrorMessage = "Nhiệt độ đo lại sau khi khắc phục tủ là bắt buộc.")]
    [Range(-80, 50, ErrorMessage = "Nhiệt độ đo phải nằm trong khoảng -80°C đến 50°C.")]
    [JsonPropertyName("postRepairTemperature")]
    public decimal PostRepairTemperature { get; set; }

    [Required(ErrorMessage = "Ghi chú kết quả khắc phục / thẩm định là bắt buộc.")]
    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    [JsonPropertyName("resolutionNotes")]
    public string ResolutionNotes { get; set; } = string.Empty;
}

public class ColdChainExcursionIncidentDto
{
    [JsonPropertyName("incidentId")] public Guid IncidentId { get; set; }
    [JsonPropertyName("incidentCode")] public string IncidentCode { get; set; } = string.Empty;
    [JsonPropertyName("locationId")] public Guid LocationId { get; set; }
    [JsonPropertyName("locationName")] public string LocationName { get; set; } = string.Empty;
    [JsonPropertyName("targetTemperature")] public decimal TargetTemperature { get; set; }
    [JsonPropertyName("observedTemperature")] public decimal ObservedTemperature { get; set; }
    [JsonPropertyName("startedAt")] public DateTime StartedAt { get; set; }
    [JsonPropertyName("detectedAt")] public DateTime DetectedAt { get; set; }
    [JsonPropertyName("affectedBagsCount")] public int AffectedBagsCount { get; set; }
    [JsonPropertyName("status")] public ColdChainIncidentStatus Status { get; set; }
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
    [JsonPropertyName("resolutionNotes")] public string? ResolutionNotes { get; set; }
    [JsonPropertyName("reportedBy")] public Guid ReportedBy { get; set; }
    [JsonPropertyName("reportedByName")] public string ReportedByName { get; set; } = string.Empty;
    [JsonPropertyName("resolvedBy")] public Guid? ResolvedBy { get; set; }
    [JsonPropertyName("resolvedByName")] public string? ResolvedByName { get; set; }
    [JsonPropertyName("resolvedAt")] public DateTime? ResolvedAt { get; set; }
    [JsonPropertyName("createdAt")] public DateTime CreatedAt { get; set; }
    [JsonPropertyName("message")] public string? Message { get; set; }
}
