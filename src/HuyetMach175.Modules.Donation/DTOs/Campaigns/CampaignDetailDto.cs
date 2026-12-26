using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Donation.DTOs.Campaigns;

public class CampaignDetailDto
{
    public Guid CampaignId { get; set; }
    public string CampaignName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string LocationName { get; set; } = string.Empty;
    public CampaignType CampaignType { get; set; } = CampaignType.EVENT;
    public string? OperatingDays { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int TargetDonations { get; set; }
    public int? MaxCapacity { get; set; }
    public bool RequireRapidHbsAg { get; set; } = true;
    public CampaignStatus Status { get; set; }
    public Guid CreatedBy { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public Guid? ApprovedBy { get; set; }
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public string? CancelledByName { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime CreatedAt { get; set; }

    public int TotalRegistered { get; set; }
    public int TotalCheckedIn { get; set; }
    public int TotalCollected { get; set; }
    public double CompletionRate { get; set; }
    public int RemainingDays { get; set; }

    public List<CampaignSlotDto> Slots { get; set; } = new List<CampaignSlotDto>();
}
