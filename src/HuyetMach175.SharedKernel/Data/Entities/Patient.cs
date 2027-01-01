using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("patients")]
public class Patient
{
    [Key]
    [Column("patient_id")]
    public Guid PatientId { get; set; } = Guid.CreateVersion7();

    [Required]
    [MaxLength(50)]
    [Column("patient_code")]
    public string PatientCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    [Column("full_name")]
    public string FullName { get; set; } = string.Empty;

    [Column("date_of_birth")]
    public DateOnly? DateOfBirth { get; set; }

    [MaxLength(10)]
    [Column("gender")]
    public string? Gender { get; set; }

    [Column("confirmed_blood_type")]
    public BloodType? ConfirmedBloodType { get; set; }

    [Column("confirmed_rh")]
    public RhFactor? ConfirmedRh { get; set; }

    [Column("has_irregular_antibody")]
    public bool HasIrregularAntibody { get; set; } = false;

    [MaxLength(500)]
    [Column("history_notes")]
    public string? HistoryNotes { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime? UpdatedAt { get; set; }

    public ICollection<BloodRequest> BloodRequests { get; set; } = new List<BloodRequest>();
    public ICollection<PatientBloodSample> BloodSamples { get; set; } = new List<PatientBloodSample>();
    public ICollection<PatientImmunohematologyTest> ImmunohematologyTests { get; set; } = new List<PatientImmunohematologyTest>();
}
