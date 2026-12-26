using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("donation_campaigns")]
public class DonationCampaign
{
    [Key]
    [Column("campaign_id")]
    public Guid CampaignId { get; set; } = Guid.CreateVersion7();

    [Required]
    [MaxLength(150)]
    [Column("campaign_name")]
    public string CampaignName { get; set; } = string.Empty;

    [Column("description")]
    public string? Description { get; set; }

    [Required]
    [MaxLength(255)]
    [Column("location_name")]
    public string LocationName { get; set; } = string.Empty;

    [Column("campaign_type")]
    public CampaignType CampaignType { get; set; } = CampaignType.EVENT;

    [MaxLength(50)]
    [Column("operating_days")]
    public string? OperatingDays { get; set; }

    [Column("start_date")]
    public DateOnly StartDate { get; set; }

    [Column("end_date")]
    public DateOnly EndDate { get; set; }

    [Column("target_donations")]
    public int TargetDonations { get; set; } = 100;

    [Column("max_capacity")]
    public int? MaxCapacity { get; set; }

    [Column("require_rapid_hbsag")]
    public bool RequireRapidHbsAg { get; set; } = true;

    [Column("status")]
    public CampaignStatus Status { get; set; } = CampaignStatus.DRAFT;

    [Column("created_by")]
    public Guid CreatedBy { get; set; }

    [Column("approved_by")]
    public Guid? ApprovedBy { get; set; }

    [MaxLength(255)]
    [Column("rejection_reason")]
    public string? RejectionReason { get; set; }

    [Column("approved_at")]
    public DateTime? ApprovedAt { get; set; }

    [Column("cancelled_by")]
    public Guid? CancelledBy { get; set; }

    [MaxLength(255)]
    [Column("cancellation_reason")]
    public string? CancellationReason { get; set; }

    [Column("cancelled_at")]
    public DateTime? CancelledAt { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(CreatedBy))]
    public User? CreatedByUser { get; set; }

    [ForeignKey(nameof(ApprovedBy))]
    public User? ApprovedByUser { get; set; }

    [ForeignKey(nameof(CancelledBy))]
    public User? CancelledByUser { get; set; }

    public ICollection<DonationCampaignSlot> Slots { get; set; } = new List<DonationCampaignSlot>();
}