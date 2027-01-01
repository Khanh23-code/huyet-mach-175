using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("blood_requests")]
public class BloodRequest
{
    [Key]
    [Column("request_id")]
    public Guid RequestId { get; set; } = Guid.CreateVersion7();

    [Required]
    [MaxLength(30)]
    [Column("request_code")]
    public string RequestCode { get; set; } = string.Empty;

    [Column("doctor_id")]
    public Guid? DoctorId { get; set; }

    [Column("patient_id")]
    public Guid? PatientId { get; set; }

    [Required]
    [MaxLength(50)]
    [Column("patient_code")]
    public string PatientCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    [Column("patient_name")]
    public string PatientName { get; set; } = string.Empty;

    [MaxLength(10)]
    [Column("patient_gender")]
    public string? PatientGender { get; set; }

    [Column("patient_date_of_birth")]
    public DateOnly? PatientDateOfBirth { get; set; }

    [Column("patient_blood_type")]
    public BloodType? PatientBloodType { get; set; }

    [Column("patient_rh")]
    public RhFactor? PatientRh { get; set; }

    [Column("has_recent_transfusion_or_pregnancy")]
    public bool HasRecentTransfusionOrPregnancy { get; set; } = false;

    [Column("issuance_mode")]
    public IssuanceMode IssuanceMode { get; set; } = IssuanceMode.FULL_CROSSMATCH;

    [MaxLength(200)]
    [Column("physician_emergency_approval")]
    public string? PhysicianEmergencyApproval { get; set; }

    [Column("urgency_level")]
    public UrgencyLevel UrgencyLevel { get; set; }

    [MaxLength(255)]
    [Column("diagnosis")]
    public string? Diagnosis { get; set; }

    [Column("status")]
    public RequestStatus Status { get; set; } = RequestStatus.PENDING;

    [MaxLength(255)]
    [Column("rejection_reason")]
    public string? RejectionReason { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(DoctorId))]
    public User? Doctor { get; set; }

    [ForeignKey(nameof(PatientId))]
    public Patient? Patient { get; set; }

    public ICollection<BloodRequestItem> Items { get; set; } = new List<BloodRequestItem>();
    public ICollection<BloodAllocation> Allocations { get; set; } = new List<BloodAllocation>();
    public ICollection<BloodHandoverSession> HandoverSessions { get; set; } = new List<BloodHandoverSession>();
    public ICollection<PatientBloodSample> PatientBloodSamples { get; set; } = new List<PatientBloodSample>();
    public ICollection<CrossmatchTest> CrossmatchTests { get; set; } = new List<CrossmatchTest>();
}
