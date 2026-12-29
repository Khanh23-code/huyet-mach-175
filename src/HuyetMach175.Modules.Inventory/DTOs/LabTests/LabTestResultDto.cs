using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Inventory.DTOs.LabTests;

public class LabTestResultDto
{
    [JsonPropertyName("testId")]
    public Guid TestId { get; set; }

    [JsonPropertyName("bagId")]
    public Guid BagId { get; set; }

    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [JsonPropertyName("hivResult")]
    public string HivResult { get; set; } = string.Empty;

    [JsonPropertyName("hbvResult")]
    public string HbvResult { get; set; } = string.Empty;

    [JsonPropertyName("hcvResult")]
    public string HcvResult { get; set; } = string.Empty;

    [JsonPropertyName("syphilisResult")]
    public string SyphilisResult { get; set; } = string.Empty;

    [JsonPropertyName("malariaResult")]
    public string? MalariaResult { get; set; }

    [JsonPropertyName("irregularAntibody")]
    public string IrregularAntibody { get; set; } = string.Empty;

    [JsonPropertyName("natHiv")]
    public string? NatHiv { get; set; }

    [JsonPropertyName("natHbv")]
    public string? NatHbv { get; set; }

    [JsonPropertyName("natHcv")]
    public string? NatHcv { get; set; }

    [JsonPropertyName("scoValue")]
    public decimal? ScoValue { get; set; }

    [JsonPropertyName("iqcPassed")]
    public bool IqcPassed { get; set; }

    [JsonPropertyName("aboForward")]
    public string? AboForward { get; set; }

    [JsonPropertyName("aboReverse")]
    public string? AboReverse { get; set; }

    [JsonPropertyName("weakDResult")]
    public string? WeakDResult { get; set; }

    [JsonPropertyName("confirmedBloodType")]
    public string ConfirmedBloodType { get; set; } = string.Empty;

    [JsonPropertyName("confirmedRhFactor")]
    public string ConfirmedRhFactor { get; set; } = string.Empty;

    [JsonPropertyName("confirmedBloodGroup")]
    public string ConfirmedBloodGroup { get; set; } = string.Empty;

    [JsonPropertyName("hasBloodGroupDiscrepancy")]
    public bool HasBloodGroupDiscrepancy { get; set; }

    [JsonPropertyName("overallConclusion")]
    public string OverallConclusion { get; set; } = string.Empty;

    [JsonPropertyName("newBagStatus")]
    public string NewBagStatus { get; set; } = string.Empty;

    [JsonPropertyName("discardReason")]
    public string? DiscardReason { get; set; }

    [JsonPropertyName("locationZone")]
    public StorageZone? LocationZone { get; set; }

    [JsonPropertyName("requiresZoneRelocation")]
    public bool RequiresZoneRelocation { get; set; }

    [JsonPropertyName("serumSampleLocation")]
    public string? SerumSampleLocation { get; set; }

    [JsonPropertyName("sampleRetentionUntil")]
    public DateOnly? SampleRetentionUntil { get; set; }

    [JsonPropertyName("din")]
    public string? Din { get; set; }

    [JsonPropertyName("notes")]
    public string? Notes { get; set; }

    [JsonPropertyName("technicianId")]
    public Guid TechnicianId { get; set; }

    [JsonPropertyName("technicianName")]
    public string TechnicianName { get; set; } = string.Empty;

    [JsonPropertyName("testedAt")]
    public DateTime TestedAt { get; set; }

    [JsonPropertyName("isApproved")]
    public bool IsApproved { get; set; }

    [JsonPropertyName("approvedBy")]
    public Guid? ApprovedBy { get; set; }

    [JsonPropertyName("approvedByName")]
    public string? ApprovedByName { get; set; }

    [JsonPropertyName("approvedAt")]
    public DateTime? ApprovedAt { get; set; }

    [JsonPropertyName("donorName")]
    public string? DonorName { get; set; }

    [JsonPropertyName("donorConfirmedBloodGroup")]
    public string? DonorConfirmedBloodGroup { get; set; }

    [JsonPropertyName("componentTypeName")]
    public string? ComponentTypeName { get; set; }

    [JsonPropertyName("volumeMl")]
    public int? VolumeMl { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}
