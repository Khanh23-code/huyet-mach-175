using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("label_print_logs")]
public class LabelPrintLog
{
    [Key]
    [Column("print_log_id")]
    public Guid PrintLogId { get; set; } = Guid.CreateVersion7();

    [Column("bag_id")]
    public Guid BagId { get; set; }

    [Column("label_stage")]
    public LabelStage LabelStage { get; set; } = LabelStage.QUARANTINE;

    [MaxLength(20)]
    [Column("din")]
    public string? Din { get; set; }

    [MaxLength(10)]
    [Column("isbt_product_code")]
    public string? IsbtProductCode { get; set; }

    [Column("is_reprint")]
    public bool IsReprint { get; set; } = false;

    [MaxLength(500)]
    [Column("reprint_reason")]
    public string? ReprintReason { get; set; }

    [Column("printed_by")]
    public Guid PrintedBy { get; set; }

    [Column("printed_at")]
    public DateTime PrintedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(BagId))]
    public BloodBag? BloodBag { get; set; }

    [ForeignKey(nameof(PrintedBy))]
    public User? PrintedByUser { get; set; }
}
