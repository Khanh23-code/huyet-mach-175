using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Donation.DTOs.BagLots;

public class BagLotDto
{
    [JsonPropertyName("bagLotId")] public Guid BagLotId { get; set; }
    [JsonPropertyName("lotNumber")] public string LotNumber { get; set; } = string.Empty;
    [JsonPropertyName("bagType")] public BagType BagType { get; set; }
    [JsonPropertyName("anticoagulantType")] public AnticoagulantType AnticoagulantType { get; set; }
    [JsonPropertyName("wholeBloodLifeDays")] public int WholeBloodLifeDays { get; set; }
    [JsonPropertyName("expiryDate")] public DateOnly ExpiryDate { get; set; }
    [JsonPropertyName("isExpired")] public bool IsExpired { get; set; }
    [JsonPropertyName("manufacturer")] public string Manufacturer { get; set; } = string.Empty;
    [JsonPropertyName("notes")] public string? Notes { get; set; }
    [JsonPropertyName("isActive")] public bool IsActive { get; set; }
    [JsonPropertyName("usedBagCount")] public int UsedBagCount { get; set; }
    [JsonPropertyName("createdAt")] public DateTime CreatedAt { get; set; }
}

public class CreateBagLotRequest
{
    [Required(ErrorMessage = "Số lô túi máu không được để trống.")]
    [MaxLength(50, ErrorMessage = "Số lô tối đa 50 ký tự.")]
    [JsonPropertyName("lotNumber")]
    public string LotNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Loại túi máu là bắt buộc.")]
    [JsonPropertyName("bagType")]
    public BagType BagType { get; set; } = BagType.TRIPLE;

    [Required(ErrorMessage = "Chất chống đông là bắt buộc.")]
    [JsonPropertyName("anticoagulantType")]
    public AnticoagulantType AnticoagulantType { get; set; } = AnticoagulantType.CPDA_1;

    [Required(ErrorMessage = "Hạn sử dụng lô túi là bắt buộc.")]
    [JsonPropertyName("expiryDate")]
    public DateOnly ExpiryDate { get; set; }

    [Required(ErrorMessage = "Hãng sản xuất không được để trống.")]
    [MaxLength(150, ErrorMessage = "Hãng sản xuất tối đa 150 ký tự.")]
    [JsonPropertyName("manufacturer")]
    public string Manufacturer { get; set; } = string.Empty;

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    [JsonPropertyName("notes")]
    public string? Notes { get; set; }
}

public class UpdateBagLotStatusRequest
{
    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }
}
