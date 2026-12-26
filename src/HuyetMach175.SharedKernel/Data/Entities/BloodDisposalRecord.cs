using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("blood_disposal_records")]
public class BloodDisposalRecord
{
    [Key]
    [Column("disposal_id")]
    public Guid DisposalId { get; set; } = Guid.CreateVersion7();

    [Required]
    [MaxLength(30)]
    [Column("disposal_code")]
    public string DisposalCode { get; set; } = string.Empty;

    [Column("reason")]
    public DisposalReason Reason { get; set; }

    [MaxLength(500)]
    [Column("notes")]
    public string? Notes { get; set; }

    [Column("status")]
    public DisposalStatus Status { get; set; } = DisposalStatus.PENDING_APPROVAL;

    [Column("total_bags")]
    public int TotalBags { get; set; }

    [Column("requested_by")]
    public Guid RequestedBy { get; set; }

    [Column("requested_at")]
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;

    [Column("approved_by")]
    public Guid? ApprovedBy { get; set; }

    [Column("approved_at")]
    public DateTime? ApprovedAt { get; set; }

    [MaxLength(500)]
    [Column("rejection_reason")]
    public string? RejectionReason { get; set; }

    [Column("disposed_by")]
    public Guid? DisposedBy { get; set; }

    [Column("disposed_at")]
    public DateTime? DisposedAt { get; set; }

    [Column("disposal_method")]
    public DisposalMethod? DisposalMethod { get; set; }

    [MaxLength(150)]
    [Column("witness_name")]
    public string? WitnessName { get; set; }

    [MaxLength(100)]
    [Column("waste_handover_doc_no")]
    public string? WasteHandoverDocNo { get; set; }

    [MaxLength(500)]
    [Column("execution_notes")]
    public string? ExecutionNotes { get; set; }

    [ForeignKey(nameof(RequestedBy))]
    public User? RequestedByUser { get; set; }

    [ForeignKey(nameof(ApprovedBy))]
    public User? ApprovedByUser { get; set; }

    [ForeignKey(nameof(DisposedBy))]
    public User? DisposedByUser { get; set; }

    public ICollection<BloodDisposalItem> Items { get; set; } = new List<BloodDisposalItem>();
}
