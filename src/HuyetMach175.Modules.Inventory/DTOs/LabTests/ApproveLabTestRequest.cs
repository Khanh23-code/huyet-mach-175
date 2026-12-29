using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace HuyetMach175.Modules.Inventory.DTOs.LabTests;

public class ApproveLabTestRequest
{
    [JsonPropertyName("resolveBloodGroupDiscrepancy")]
    public bool ResolveBloodGroupDiscrepancy { get; set; } = false;

    [MaxLength(500, ErrorMessage = "Ghi chú phê duyệt tối đa 500 ký tự.")]
    [JsonPropertyName("notes")]
    public string? Notes { get; set; }
}
