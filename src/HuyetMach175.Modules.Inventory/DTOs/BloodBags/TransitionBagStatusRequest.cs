using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Inventory.DTOs.BloodBags;

public class TransitionBagStatusRequest
{
    [Required(ErrorMessage = "Mã vạch túi máu (barcode) là bắt buộc.")]
    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Trạng thái đích (targetStatus) là bắt buộc.")]
    [JsonPropertyName("targetStatus")]
    public BagStatus TargetStatus { get; set; }

    [JsonPropertyName("storageLocationId")]
    public Guid? StorageLocationId { get; set; }

    [MaxLength(255, ErrorMessage = "Ghi chú không được vượt quá 255 ký tự.")]
    [JsonPropertyName("notes")]
    public string? Notes { get; set; }

    /// <summary>
    /// Trạng thái gốc kỳ vọng của túi máu tại thời điểm xếp lệnh (chống ghi đè mù từ hàng đợi ngoại tuyến).
    /// </summary>
    [JsonPropertyName("expectedCurrentStatus")]
    public BagStatus? ExpectedCurrentStatus { get; set; }

    /// <summary>
    /// Phiên bản dòng (xmin) kỳ vọng của túi máu tại thời điểm quét (chống xung đột cập nhật đồng thời).
    /// </summary>
    [JsonPropertyName("expectedRowVersion")]
    public uint? ExpectedRowVersion { get; set; }

    /// <summary>
    /// Khóa chống thực thi lặp (idempotency) khi gửi lại lệnh ngoại tuyến.
    /// </summary>
    [MaxLength(100, ErrorMessage = "IdempotencyKey tối đa 100 ký tự.")]
    [JsonPropertyName("idempotencyKey")]
    public string? IdempotencyKey { get; set; }
}

