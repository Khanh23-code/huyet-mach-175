using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("stock_count_sessions")]
public class StockCountSession
{
    [Key]
    [Column("stock_count_id")]
    public Guid StockCountId { get; set; } = Guid.CreateVersion7();

    [Required]
    [MaxLength(30)]
    [Column("session_code")]
    public string SessionCode { get; set; } = string.Empty;

    [Column("location_id")]
    public Guid? LocationId { get; set; }

    [Column("status")]
    public StockCountStatus Status { get; set; } = StockCountStatus.IN_PROGRESS;

    [Column("expected_bags_count")]
    public int ExpectedBagsCount { get; set; }

    [Column("scanned_bags_count")]
    public int ScannedBagsCount { get; set; }

    [Column("matched_bags_count")]
    public int MatchedBagsCount { get; set; }

    [Column("missing_bags_count")]
    public int MissingBagsCount { get; set; }

    [Column("unexpected_bags_count")]
    public int UnexpectedBagsCount { get; set; }

    [MaxLength(500)]
    [Column("notes")]
    public string? Notes { get; set; }

    [Column("started_by")]
    public Guid StartedBy { get; set; }

    [Column("started_at")]
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    [Column("completed_by")]
    public Guid? CompletedBy { get; set; }

    [Column("completed_at")]
    public DateTime? CompletedAt { get; set; }

    [ForeignKey(nameof(LocationId))]
    public StorageLocation? Location { get; set; }

    [ForeignKey(nameof(StartedBy))]
    public User? StartedByUser { get; set; }

    [ForeignKey(nameof(CompletedBy))]
    public User? CompletedByUser { get; set; }

    public ICollection<StockCountItem> Items { get; set; } = new List<StockCountItem>();
}
