using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("patient_immunohematology_tests")]
public class PatientImmunohematologyTest
{
    [Key]
    [Column("test_id")]
    public Guid TestId { get; set; } = Guid.CreateVersion7();

    [Column("sample_id")]
    public Guid SampleId { get; set; }

    [Column("patient_id")]
    public Guid PatientId { get; set; }

    [Column("request_id")]
    public Guid? RequestId { get; set; }

    [Column("abo_forward")]
    public BloodType AboForward { get; set; }

    [Column("abo_reverse")]
    public BloodType AboReverse { get; set; }

    [Column("confirmed_blood_type")]
    public BloodType ConfirmedBloodType { get; set; }

    [Column("confirmed_rh")]
    public RhFactor ConfirmedRh { get; set; }

    [Column("antibody_screen_result")]
    public TestResult AntibodyScreenResult { get; set; } = TestResult.NEGATIVE;

    [MaxLength(300)]
    [Column("antibody_details")]
    public string? AntibodyDetails { get; set; }

    [Column("has_historical_discrepancy")]
    public bool HasHistoricalDiscrepancy { get; set; } = false;

    [MaxLength(500)]
    [Column("discrepancy_notes")]
    public string? DiscrepancyNotes { get; set; }

    [Column("is_historical_discrepancy_resolved")]
    public bool IsHistoricalDiscrepancyResolved { get; set; } = false;

    [Column("performed_by")]
    public Guid PerformedBy { get; set; }

    [Column("performed_at")]
    public DateTime PerformedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(500)]
    [Column("notes")]
    public string? Notes { get; set; }

    [ForeignKey(nameof(SampleId))]
    public PatientBloodSample? Sample { get; set; }

    [ForeignKey(nameof(PatientId))]
    public Patient? Patient { get; set; }

    [ForeignKey(nameof(RequestId))]
    public BloodRequest? Request { get; set; }

    [ForeignKey(nameof(PerformedBy))]
    public User? PerformedByUser { get; set; }
}
