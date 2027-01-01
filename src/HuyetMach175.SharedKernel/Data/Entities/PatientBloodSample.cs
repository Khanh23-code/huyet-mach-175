using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("patient_blood_samples")]
public class PatientBloodSample
{
    [Key]
    [Column("sample_id")]
    public Guid SampleId { get; set; } = Guid.CreateVersion7();

    [Required]
    [MaxLength(40)]
    [Column("sample_code")]
    public string SampleCode { get; set; } = string.Empty;

    [Column("patient_id")]
    public Guid PatientId { get; set; }

    [Column("request_id")]
    public Guid? RequestId { get; set; }

    [Column("collected_at")]
    public DateTime CollectedAt { get; set; }

    [Column("received_at")]
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;

    [Column("received_by")]
    public Guid ReceivedBy { get; set; }

    [Column("has_recent_transfusion_or_pregnancy")]
    public bool HasRecentTransfusionOrPregnancy { get; set; } = false;

    [Column("expires_at")]
    public DateTime? ExpiresAt { get; set; }

    [Column("retention_until")]
    public DateTime RetentionUntil { get; set; }

    [Column("condition")]
    public PatientSampleCondition Condition { get; set; } = PatientSampleCondition.ACCEPTABLE;

    [Column("is_acceptable")]
    public bool IsAcceptable { get; set; } = true;

    [MaxLength(300)]
    [Column("rejection_notes")]
    public string? RejectionNotes { get; set; }

    [MaxLength(150)]
    [Column("storage_location_note")]
    public string? StorageLocationNote { get; set; }

    [ForeignKey(nameof(PatientId))]
    public Patient? Patient { get; set; }

    [ForeignKey(nameof(RequestId))]
    public BloodRequest? Request { get; set; }

    [ForeignKey(nameof(ReceivedBy))]
    public User? ReceivedByUser { get; set; }

    public ICollection<PatientImmunohematologyTest> ImmunohematologyTests { get; set; } = new List<PatientImmunohematologyTest>();
    public ICollection<CrossmatchTest> CrossmatchTests { get; set; } = new List<CrossmatchTest>();
}
