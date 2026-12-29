using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Inventory.DTOs.LabTests;

public class RecordLabTestRequest
{
    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("bagId")]
    public string? BagId { get; set; }

    [Required(ErrorMessage = "Kết quả xét nghiệm HIV là bắt buộc.")]
    [JsonPropertyName("hivResult")]
    public TestResult HivResult { get; set; }

    [Required(ErrorMessage = "Kết quả xét nghiệm HBV là bắt buộc.")]
    [JsonPropertyName("hbvResult")]
    public TestResult HbvResult { get; set; }

    [Required(ErrorMessage = "Kết quả xét nghiệm HCV là bắt buộc.")]
    [JsonPropertyName("hcvResult")]
    public TestResult HcvResult { get; set; }

    [Required(ErrorMessage = "Kết quả xét nghiệm Giang mai là bắt buộc.")]
    [JsonPropertyName("syphilisResult")]
    public TestResult SyphilisResult { get; set; }

    [Required(ErrorMessage = "Kết quả xét nghiệm Sốt rét (tác nhân thứ 5) là bắt buộc.")]
    [JsonPropertyName("malariaResult")]
    public TestResult? MalariaResult { get; set; }

    [Required(ErrorMessage = "Kết quả sàng lọc kháng thể bất thường là bắt buộc.")]
    [JsonPropertyName("irregularAntibody")]
    public TestResult? IrregularAntibody { get; set; }

    [Required(ErrorMessage = "Kết quả NAT-HIV là bắt buộc.")]
    [JsonPropertyName("natHiv")]
    public TestResult? NatHiv { get; set; }

    [Required(ErrorMessage = "Kết quả NAT-HBV là bắt buộc.")]
    [JsonPropertyName("natHbv")]
    public TestResult? NatHbv { get; set; }

    [Required(ErrorMessage = "Kết quả NAT-HCV là bắt buộc.")]
    [JsonPropertyName("natHcv")]
    public TestResult? NatHcv { get; set; }

    [JsonPropertyName("scoValue")]
    public decimal? ScoValue { get; set; }

    [JsonPropertyName("iqcPassed")]
    public bool IqcPassed { get; set; } = true;

    [Required(ErrorMessage = "Kết quả định nhóm ABO bằng huyết thanh mẫu (Forward) là bắt buộc.")]
    [JsonPropertyName("aboForward")]
    public BloodType? AboForward { get; set; }

    [Required(ErrorMessage = "Kết quả định nhóm ABO bằng hồng cầu mẫu (Reverse) là bắt buộc.")]
    [JsonPropertyName("aboReverse")]
    public BloodType? AboReverse { get; set; }

    [JsonPropertyName("weakDResult")]
    public TestResult? WeakDResult { get; set; }

    [Required(ErrorMessage = "Nhóm máu ABO khẳng định là bắt buộc.")]
    [JsonPropertyName("confirmedBloodType")]
    public BloodType ConfirmedBloodType { get; set; }

    [Required(ErrorMessage = "Yếu tố Rh khẳng định là bắt buộc.")]
    [JsonPropertyName("confirmedRhFactor")]
    public RhFactor ConfirmedRhFactor { get; set; }

    [JsonPropertyName("confirmedRh")]
    public RhFactor? ConfirmedRh
    {
        get => ConfirmedRhFactor;
        set { if (value.HasValue) ConfirmedRhFactor = value.Value; }
    }

    [MaxLength(100, ErrorMessage = "Vị trí lưu mẫu huyết thanh tối đa 100 ký tự.")]
    [JsonPropertyName("serumSampleLocation")]
    public string? SerumSampleLocation { get; set; }

    [MaxLength(20, ErrorMessage = "Mã DIN tối đa 20 ký tự.")]
    [JsonPropertyName("din")]
    public string? Din { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    [JsonPropertyName("notes")]
    public string? Notes { get; set; }
}
