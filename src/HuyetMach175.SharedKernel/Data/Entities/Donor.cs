using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("donors")]
public class Donor
{
    [Key]
    [Column("donor_id")]
    public Guid DonorId { get; set; } = Guid.CreateVersion7();

    [Required]
    [MaxLength(12)]
    [Column("citizen_id")]
    public string CitizenId { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    [Column("full_name")]
    public string FullName { get; set; } = string.Empty;

    [Column("date_of_birth")]
    public DateOnly DateOfBirth { get; set; }

    [Required]
    [MaxLength(10)]
    [Column("gender")]
    public string Gender { get; set; } = string.Empty;

    [Required]
    [MaxLength(15)]
    [Column("phone_number")]
    public string PhoneNumber { get; set; } = string.Empty;

    [MaxLength(100)]
    [Column("email")]
    public string? Email { get; set; }

    [Column("blood_type")]
    public BloodType? BloodType { get; set; }

    [Column("rh_factor")]
    public RhFactor? RhFactor { get; set; }

    [Column("is_lab_confirmed_blood_group")]
    public bool IsLabConfirmedBloodGroup { get; set; } = false;

    [Column("total_donations")]
    public int TotalDonations { get; set; } = 0;

    [Column("last_donation_date")]
    public DateOnly? LastDonationDate { get; set; }

    [Column("is_permanently_deferred")]
    public bool IsPermanentlyDeferred { get; set; } = false;

    [Column("deferred_until")]
    public DateOnly? DeferredUntil { get; set; }

    [MaxLength(50)]
    [Column("deferral_reason_code")]
    public string? DeferralReasonCode { get; set; }

    [MaxLength(500)]
    [Column("permanent_deferral_reason")]
    public string? PermanentDeferralReason { get; set; }

    public ICollection<DonationAppointment> Appointments { get; set; } = new List<DonationAppointment>();
    public ICollection<NotificationDelivery> NotificationDeliveries { get; set; } = new List<NotificationDelivery>();
}
