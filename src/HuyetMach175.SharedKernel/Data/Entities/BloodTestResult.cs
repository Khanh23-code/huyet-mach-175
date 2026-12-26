using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("blood_test_results")]
public class BloodTestResult
{
    [Key]
    [Column("test_id")]
    public Guid TestId { get; set; } = Guid.CreateVersion7();

    [Column("bag_id")]
    public Guid BagId { get; set; }

    [Column("technician_id")]
    public Guid TechnicianId { get; set; }

    [Column("hiv_result")]
    public TestResult HivResult { get; set; }

    [Column("hbv_result")]
    public TestResult HbvResult { get; set; }

    [Column("hcv_result")]
    public TestResult HcvResult { get; set; }

    [Column("syphilis_result")]
    public TestResult SyphilisResult { get; set; }

    [Column("malaria_result")]
    public TestResult? MalariaResult { get; set; }

    [Column("irregular_antibody")]
    public TestResult IrregularAntibody { get; set; } = TestResult.NEGATIVE;

    [Column("nat_hiv")]
    public TestResult? NatHiv { get; set; }

    [Column("nat_hbv")]
    public TestResult? NatHbv { get; set; }

    [Column("nat_hcv")]
    public TestResult? NatHcv { get; set; }

    [Column("sco_value", TypeName = "numeric(8,3)")]
    public decimal? ScoValue { get; set; }

    [Column("iqc_passed")]
    public bool IqcPassed { get; set; } = true;

    [Column("abo_forward")]
    public BloodType? AboForward { get; set; }

    [Column("abo_reverse")]
    public BloodType? AboReverse { get; set; }

    [Column("weak_d_result")]
    public TestResult? WeakDResult { get; set; }

    [Column("confirmed_blood_type")]
    public BloodType ConfirmedBloodType { get; set; }

    [Column("confirmed_rh")]
    public RhFactor ConfirmedRh { get; set; }

    [Column("has_blood_group_discrepancy")]
    public bool HasBloodGroupDiscrepancy { get; set; } = false;

    [Column("overall_conclusion")]
    public OverallConclusion OverallConclusion { get; set; }

    [Column("double_checked_by")]
    public Guid? DoubleCheckedBy { get; set; }

    [Column("approved_by")]
    public Guid? ApprovedBy { get; set; }

    [Column("approved_at")]
    public DateTime? ApprovedAt { get; set; }

    [MaxLength(100)]
    [Column("serum_sample_location")]
    public string? SerumSampleLocation { get; set; }

    [Column("sample_retention_until")]
    public DateOnly? SampleRetentionUntil { get; set; }

    [MaxLength(20)]
    [Column("din")]
    public string? Din { get; set; }

    [MaxLength(500)]
    [Column("notes")]
    public string? Notes { get; set; }

    [Column("tested_at")]
    public DateTime TestedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(BagId))]
    public BloodBag? Bag { get; set; }

    [ForeignKey(nameof(TechnicianId))]
    public User? Technician { get; set; }

    [ForeignKey(nameof(DoubleCheckedBy))]
    public User? DoubleCheckedByUser { get; set; }

    [ForeignKey(nameof(ApprovedBy))]
    public User? ApprovedByUser { get; set; }
}
