using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("stock_count_items")]
public class StockCountItem
{
    [Key]
    [Column("item_id")]
    public Guid ItemId { get; set; } = Guid.CreateVersion7();

    [Column("stock_count_id")]
    public Guid StockCountId { get; set; }

    [Column("bag_id")]
    public Guid? BagId { get; set; }

    [Required]
    [MaxLength(50)]
    [Column("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [Column("expected_location_id")]
    public Guid? ExpectedLocationId { get; set; }

    [Column("actual_location_id")]
    public Guid? ActualLocationId { get; set; }

    [Column("match_status")]
    public StockCountItemMatchStatus MatchStatus { get; set; } = StockCountItemMatchStatus.MISSING;

    [Column("scanned_at")]
    public DateTime? ScannedAt { get; set; }

    [Column("scanned_by")]
    public Guid? ScannedBy { get; set; }

    [MaxLength(500)]
    [Column("notes")]
    public string? Notes { get; set; }

    [ForeignKey(nameof(StockCountId))]
    public StockCountSession? StockCountSession { get; set; }

    [ForeignKey(nameof(BagId))]
    public BloodBag? BloodBag { get; set; }

    [ForeignKey(nameof(ExpectedLocationId))]
    public StorageLocation? ExpectedLocation { get; set; }

    [ForeignKey(nameof(ActualLocationId))]
    public StorageLocation? ActualLocation { get; set; }

    [ForeignKey(nameof(ScannedBy))]
    public User? ScannedByUser { get; set; }
}
