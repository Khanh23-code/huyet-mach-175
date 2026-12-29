using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Inventory.DTOs.BloodBags;

public class RegisterExternalBloodBagRequest
{
    [Required(ErrorMessage = "Đơn vị cung cấp là bắt buộc.")]
    [MaxLength(150, ErrorMessage = "Tên đơn vị cung cấp không vượt quá 150 ký tự.")]
    [JsonPropertyName("externalUnitName")]
    public string ExternalUnitName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mã túi của đơn vị ngoài là bắt buộc.")]
    [MaxLength(100, ErrorMessage = "Mã túi ngoài không vượt quá 100 ký tự.")]
    [JsonPropertyName("externalCode")]
    public string ExternalCode { get; set; } = string.Empty;

    [JsonPropertyName("componentTypeCode")]
    public ComponentCode ComponentTypeCode { get; set; } = ComponentCode.WB;

    [MaxLength(30, ErrorMessage = "Mã DIN đơn vị ngoài tối đa 30 ký tự.")]
    [JsonPropertyName("externalDin")]
    public string? ExternalDin { get; set; }

    [MaxLength(20, ErrorMessage = "Mã sản phẩm đơn vị ngoài tối đa 20 ký tự.")]
    [JsonPropertyName("externalProductCode")]
    public string? ExternalProductCode { get; set; }

    [Required(ErrorMessage = "Nhóm máu ABO là bắt buộc.")]
    [JsonPropertyName("bloodType")]
    public BloodType? BloodType { get; set; }

    [Required(ErrorMessage = "Yếu tố Rh là bắt buộc.")]
    [JsonPropertyName("rhFactor")]
    public RhFactor? RhFactor { get; set; }

    [Range(30, 600, ErrorMessage = "Thể tích phải từ 30 đến 600 ml.")]
    [JsonPropertyName("volumeMl")]
    public int VolumeMl { get; set; }

    [Required(ErrorMessage = "Thời gian thu thập là bắt buộc.")]
    [JsonPropertyName("collectedAt")]
    public DateTime CollectedAt { get; set; }

    [JsonPropertyName("expiredAt")]
    public DateTime? ExpiredAt { get; set; }

    [Required(ErrorMessage = "Nhiệt độ tiếp nhận là bắt buộc.")]
    [JsonPropertyName("receivedTemperature")]
    public decimal ReceivedTemperature { get; set; }

    [Required(ErrorMessage = "Vị trí lưu trữ là bắt buộc.")]
    [JsonPropertyName("storageLocationId")]
    public Guid StorageLocationId { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú kiểm tra tiếp nhận tối đa 500 ký tự.")]
    [JsonPropertyName("intakeInspectionNote")]
    public string? IntakeInspectionNote { get; set; }
}
