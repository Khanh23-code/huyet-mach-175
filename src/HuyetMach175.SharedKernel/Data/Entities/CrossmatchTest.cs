using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("crossmatch_tests")]
public class CrossmatchTest
{
    [Key]
    [Column("crossmatch_id")]
    public Guid CrossmatchId { get; set; } = Guid.CreateVersion7();

    [Column("allocation_id")]
    public Guid AllocationId { get; set; }

    [Column("request_id")]
    public Guid RequestId { get; set; }

    [Column("bag_id")]
    public Guid BagId { get; set; }

    [Column("sample_id")]
    public Guid SampleId { get; set; }

    [Column("saline_22c_result")]
    public CrossmatchPhaseResult Saline22CResult { get; set; } = CrossmatchPhaseResult.PENDING;

    [Column("incubation_37c_result")]
    public CrossmatchPhaseResult Incubation37CResult { get; set; } = CrossmatchPhaseResult.PENDING;

    [Column("ahg_gelcard_result")]
    public CrossmatchPhaseResult AhgGelcardResult { get; set; } = CrossmatchPhaseResult.PENDING;

    [Column("auto_control_result")]
    public CrossmatchPhaseResult AutoControlResult { get; set; } = CrossmatchPhaseResult.PENDING;

    [Column("overall_result")]
    public CrossmatchOverallResult OverallResult { get; set; } = CrossmatchOverallResult.PENDING;

    [Column("is_retrospective")]
    public bool IsRetrospective { get; set; } = false;

    [Column("segment_retention_until")]
    public DateTime? SegmentRetentionUntil { get; set; }

    [Column("performed_by")]
    public Guid PerformedBy { get; set; }

    [Column("performed_at")]
    public DateTime PerformedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_by")]
    public Guid? UpdatedBy { get; set; }

    [Column("updated_at")]
    public DateTime? UpdatedAt { get; set; }

    [MaxLength(500)]
    [Column("notes")]
    public string? Notes { get; set; }

    [ForeignKey(nameof(AllocationId))]
    public BloodAllocation? Allocation { get; set; }

    [ForeignKey(nameof(RequestId))]
    public BloodRequest? Request { get; set; }

    [ForeignKey(nameof(BagId))]
    public BloodBag? Bag { get; set; }

    [ForeignKey(nameof(SampleId))]
    public PatientBloodSample? Sample { get; set; }

    [ForeignKey(nameof(PerformedBy))]
    public User? PerformedByUser { get; set; }

    [ForeignKey(nameof(UpdatedBy))]
    public User? UpdatedByUser { get; set; }
}
