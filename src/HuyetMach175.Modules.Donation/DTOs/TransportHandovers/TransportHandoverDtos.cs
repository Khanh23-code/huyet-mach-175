using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Donation.DTOs.TransportHandovers;

public class EligibleTransportSessionDto
{
    [JsonPropertyName("sessionId")] public Guid SessionId { get; set; }
    [JsonPropertyName("campaignId")] public Guid? CampaignId { get; set; }
    [JsonPropertyName("campaignName")] public string? CampaignName { get; set; }
    [JsonPropertyName("donorName")] public string DonorName { get; set; } = string.Empty;
    [JsonPropertyName("bagBarcode")] public string BagBarcode { get; set; } = string.Empty;
    [JsonPropertyName("bloodGroup")] public string BloodGroup { get; set; } = string.Empty;
    [JsonPropertyName("volumeMl")] public int VolumeMl { get; set; }
    [JsonPropertyName("bagLotNumber")] public string? BagLotNumber { get; set; }
    [JsonPropertyName("completedAt")] public DateTime? CompletedAt { get; set; }
    [JsonPropertyName("isSlowCollectionWarning")] public bool IsSlowCollectionWarning { get; set; }
}

public class CreateTransportHandoverRequest
{
    [JsonPropertyName("campaignId")]
    public Guid? CampaignId { get; set; }

    [Required(ErrorMessage = "Mã thùng lạnh vận chuyển không được để trống.")]
    [MaxLength(50, ErrorMessage = "Mã thùng lạnh tối đa 50 ký tự.")]
    [JsonPropertyName("boxCode")]
    public string BoxCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Chế độ nhiệt độ vận chuyển là bắt buộc.")]
    [JsonPropertyName("temperatureMode")]
    public TransportTemperatureMode TemperatureMode { get; set; } = TransportTemperatureMode.COLD_2_TO_6;

    [Required(ErrorMessage = "Nhiệt độ đóng thùng là bắt buộc.")]
    [JsonPropertyName("dispatchedTemperatureCelsius")]
    public decimal DispatchedTemperatureCelsius { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    [JsonPropertyName("notes")]
    public string? Notes { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn ít nhất 1 phiên/túi máu để đóng thùng.")]
    [MinLength(1, ErrorMessage = "Vui lòng chọn ít nhất 1 phiên/túi máu để đóng thùng.")]
    [JsonPropertyName("sessionIds")]
    public List<Guid> SessionIds { get; set; } = new();
}

public class ReceiveTransportHandoverRequest
{
    [Required(ErrorMessage = "Nhiệt độ đo lúc tiếp nhận thùng là bắt buộc.")]
    [JsonPropertyName("receivedTemperatureCelsius")]
    public decimal ReceivedTemperatureCelsius { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự.")]
    [JsonPropertyName("notes")]
    public string? Notes { get; set; }
}

public class TransportHandoverItemDto
{
    [JsonPropertyName("sessionId")] public Guid SessionId { get; set; }
    [JsonPropertyName("donorName")] public string DonorName { get; set; } = string.Empty;
    [JsonPropertyName("bagBarcode")] public string BagBarcode { get; set; } = string.Empty;
    [JsonPropertyName("bloodGroup")] public string BloodGroup { get; set; } = string.Empty;
    [JsonPropertyName("volumeMl")] public int VolumeMl { get; set; }
    [JsonPropertyName("bagLotNumber")] public string? BagLotNumber { get; set; }
    [JsonPropertyName("completedAt")] public DateTime? CompletedAt { get; set; }
}

public class TransportHandoverDto
{
    [JsonPropertyName("transportHandoverId")] public Guid TransportHandoverId { get; set; }
    [JsonPropertyName("handoverCode")] public string HandoverCode { get; set; } = string.Empty;
    [JsonPropertyName("campaignId")] public Guid? CampaignId { get; set; }
    [JsonPropertyName("campaignName")] public string? CampaignName { get; set; }
    [JsonPropertyName("boxCode")] public string BoxCode { get; set; } = string.Empty;
    [JsonPropertyName("temperatureMode")] public TransportTemperatureMode TemperatureMode { get; set; }
    [JsonPropertyName("dispatchedTemperatureCelsius")] public decimal DispatchedTemperatureCelsius { get; set; }
    [JsonPropertyName("status")] public TransportHandoverStatus Status { get; set; }
    [JsonPropertyName("dispatchedBy")] public Guid DispatchedBy { get; set; }
    [JsonPropertyName("dispatchedByName")] public string? DispatchedByName { get; set; }
    [JsonPropertyName("dispatchedAt")] public DateTime DispatchedAt { get; set; }
    [JsonPropertyName("receivedBy")] public Guid? ReceivedBy { get; set; }
    [JsonPropertyName("receivedByName")] public string? ReceivedByName { get; set; }
    [JsonPropertyName("receivedAt")] public DateTime? ReceivedAt { get; set; }
    [JsonPropertyName("receivedTemperatureCelsius")] public decimal? ReceivedTemperatureCelsius { get; set; }
    [JsonPropertyName("notes")] public string? Notes { get; set; }
    [JsonPropertyName("totalBags")] public int TotalBags { get; set; }
    [JsonPropertyName("totalVolumeMl")] public int TotalVolumeMl { get; set; }
    [JsonPropertyName("items")] public List<TransportHandoverItemDto> Items { get; set; } = new();
}
