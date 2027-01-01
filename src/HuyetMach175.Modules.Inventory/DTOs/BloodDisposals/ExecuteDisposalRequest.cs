using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Inventory.DTOs.BloodDisposals;

public class ExecuteDisposalRequest
{
    [Required(ErrorMessage = "Vui lòng chọn phương pháp tiêu hủy.")]
    [JsonPropertyName("disposalMethod")]
    public DisposalMethod? DisposalMethod { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập họ tên người chứng kiến tiêu hủy.")]
    [MaxLength(150, ErrorMessage = "Tên người chứng kiến không được vượt quá 150 ký tự.")]
    [JsonPropertyName("witnessName")]
    public string WitnessName { get; set; } = string.Empty;

    [MaxLength(100, ErrorMessage = "Số biên bản bàn giao chất thải y tế không được vượt quá 100 ký tự.")]
    [JsonPropertyName("wasteHandoverDocNo")]
    public string? WasteHandoverDocNo { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú thực thi không được vượt quá 500 ký tự.")]
    [JsonPropertyName("executionNotes")]
    public string? ExecutionNotes { get; set; }
}
