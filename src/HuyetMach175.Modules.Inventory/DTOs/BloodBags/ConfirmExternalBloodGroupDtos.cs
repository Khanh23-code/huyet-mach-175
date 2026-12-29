using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Inventory.DTOs.BloodBags;

public class ConfirmExternalBloodGroupRequest
{
    [Required(ErrorMessage = "Kết quả định nhóm ABO bằng huyết thanh mẫu là bắt buộc.")]
    [JsonPropertyName("aboForward")]
    public BloodType? AboForward { get; set; }

    [Required(ErrorMessage = "Kết quả định nhóm ABO bằng hồng cầu mẫu là bắt buộc.")]
    [JsonPropertyName("aboReverse")]
    public BloodType? AboReverse { get; set; }

    [Required(ErrorMessage = "Yếu tố Rh xác nhận là bắt buộc.")]
    [JsonPropertyName("confirmedRhFactor")]
    public RhFactor? ConfirmedRhFactor { get; set; }

    [JsonPropertyName("weakDResult")]
    public TestResult? WeakDResult { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    [JsonPropertyName("notes")]
    public string? Notes { get; set; }
}

public class ConfirmExternalBloodGroupResponse
{
    [JsonPropertyName("bagId")] public Guid BagId { get; set; }
    [JsonPropertyName("barcode")] public string Barcode { get; set; } = string.Empty;
    [JsonPropertyName("labelBloodGroup")] public string LabelBloodGroup { get; set; } = string.Empty;
    [JsonPropertyName("confirmedBloodGroup")] public string ConfirmedBloodGroup { get; set; } = string.Empty;
    [JsonPropertyName("matched")] public bool Matched { get; set; }
    [JsonPropertyName("newStatus")] public string NewStatus { get; set; } = string.Empty;
    [JsonPropertyName("confirmatoryTypedAt")] public DateTime ConfirmatoryTypedAt { get; set; }
    [JsonPropertyName("confirmatoryTypedByName")] public string ConfirmatoryTypedByName { get; set; } = string.Empty;
    [JsonPropertyName("message")] public string Message { get; set; } = string.Empty;
}

public class ExternalPendingRetypingDto
{
    [JsonPropertyName("bagId")] public Guid BagId { get; set; }
    [JsonPropertyName("barcode")] public string Barcode { get; set; } = string.Empty;
    [JsonPropertyName("externalUnitName")] public string ExternalUnitName { get; set; } = string.Empty;
    [JsonPropertyName("externalCode")] public string ExternalCode { get; set; } = string.Empty;
    [JsonPropertyName("externalDin")] public string? ExternalDin { get; set; }
    [JsonPropertyName("externalProductCode")] public string? ExternalProductCode { get; set; }
    [JsonPropertyName("componentTypeCode")] public string ComponentTypeCode { get; set; } = string.Empty;
    [JsonPropertyName("componentTypeName")] public string ComponentTypeName { get; set; } = string.Empty;
    [JsonPropertyName("labelBloodType")] public string LabelBloodType { get; set; } = string.Empty;
    [JsonPropertyName("labelRhFactor")] public string LabelRhFactor { get; set; } = string.Empty;
    [JsonPropertyName("labelBloodGroup")] public string LabelBloodGroup { get; set; } = string.Empty;
    [JsonPropertyName("volumeMl")] public int VolumeMl { get; set; }
    [JsonPropertyName("receivedTemperature")] public decimal? ReceivedTemperature { get; set; }
    [JsonPropertyName("storageLocationName")] public string? StorageLocationName { get; set; }
    [JsonPropertyName("collectedAt")] public DateTime CollectedAt { get; set; }
    [JsonPropertyName("expiredAt")] public DateTime ExpiredAt { get; set; }
    [JsonPropertyName("intakeInspectionNote")] public string? IntakeInspectionNote { get; set; }
    [JsonPropertyName("isExpired")] public bool IsExpired { get; set; }
}
