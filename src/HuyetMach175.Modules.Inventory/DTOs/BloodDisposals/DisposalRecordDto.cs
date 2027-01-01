using System.Text.Json.Serialization;

namespace HuyetMach175.Modules.Inventory.DTOs.BloodDisposals;

public class DisposalRecordDto
{
    [JsonPropertyName("disposalId")]
    public Guid DisposalId { get; set; }

    [JsonPropertyName("disposalCode")]
    public string DisposalCode { get; set; } = string.Empty;

    [JsonPropertyName("totalBags")]
    public int TotalBags { get; set; }

    [JsonPropertyName("totalVolumeMl")]
    public int TotalVolumeMl { get; set; }

    [JsonPropertyName("barcodesSummary")]
    public string BarcodesSummary { get; set; } = string.Empty;

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;

    [JsonPropertyName("reasonText")]
    public string ReasonText { get; set; } = string.Empty;

    [JsonPropertyName("notes")]
    public string? Notes { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("statusText")]
    public string StatusText { get; set; } = string.Empty;

    [JsonPropertyName("requestedBy")]
    public Guid RequestedBy { get; set; }

    [JsonPropertyName("requestedByName")]
    public string RequestedByName { get; set; } = string.Empty;

    [JsonPropertyName("requestedAt")]
    public DateTime RequestedAt { get; set; }

    [JsonPropertyName("approvedBy")]
    public Guid? ApprovedBy { get; set; }

    [JsonPropertyName("approvedByName")]
    public string? ApprovedByName { get; set; }

    [JsonPropertyName("approvedAt")]
    public DateTime? ApprovedAt { get; set; }

    [JsonPropertyName("rejectionReason")]
    public string? RejectionReason { get; set; }

    [JsonPropertyName("disposedBy")]
    public Guid? DisposedBy { get; set; }

    [JsonPropertyName("disposedByName")]
    public string? DisposedByName { get; set; }

    [JsonPropertyName("disposedAt")]
    public DateTime? DisposedAt { get; set; }

    [JsonPropertyName("disposalMethod")]
    public string? DisposalMethod { get; set; }

    [JsonPropertyName("disposalMethodText")]
    public string? DisposalMethodText { get; set; }

    [JsonPropertyName("witnessName")]
    public string? WitnessName { get; set; }

    [JsonPropertyName("wasteHandoverDocNo")]
    public string? WasteHandoverDocNo { get; set; }

    [JsonPropertyName("executionNotes")]
    public string? ExecutionNotes { get; set; }
}
