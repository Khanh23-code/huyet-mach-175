using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Donation.DTOs.Sessions;

public class StartCollectionRequest
{
    [JsonPropertyName("bagLotId")]
    public Guid? BagLotId { get; set; }
}

public class VerifySampleTubeRequest
{
    [Required(ErrorMessage = "Mã vạch ống mẫu không được để trống.")]
    [MaxLength(100)]
    [JsonPropertyName("scannedBarcode")]
    public string ScannedBarcode { get; set; } = string.Empty;
}

public class PostDonationRequest
{
    [JsonPropertyName("reactionSeverity")]
    public PostDonationReactionSeverity? ReactionSeverity { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú phản ứng sau hiến tối đa 500 ký tự.")]
    [JsonPropertyName("postDonationReaction")]
    public string? PostDonationReaction { get; set; }

    [JsonPropertyName("confirmRestCompleted")]
    public bool ConfirmRestCompleted { get; set; } = false;

    [JsonPropertyName("issueCertificate")]
    public bool IssueCertificate { get; set; } = false;
}
