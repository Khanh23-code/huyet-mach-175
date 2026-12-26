using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("blood_bags")]
public class BloodBag
{
    [Key]
    [Column("bag_id")]
    public Guid BagId { get; set; } = Guid.CreateVersion7();

    [Required]
    [MaxLength(50)]
    [Column("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [Column("parent_bag_id")]
    public Guid? ParentBagId { get; set; }

    [Column("session_id")]
    public Guid? SessionId { get; set; }

    [Column("bag_lot_id")]
    public Guid? BagLotId { get; set; }

    [MaxLength(50)]
    [Column("bag_lot_number")]
    public string? BagLotNumber { get; set; }

    [Column("component_type_id")]
    public Guid ComponentTypeId { get; set; }

    [Column("location_id")]
    public Guid? LocationId { get; set; }

    [Column("blood_type")]
    public BloodType BloodType { get; set; }

    [Column("rh_factor")]
    public RhFactor RhFactor { get; set; }

    [Column("volume_ml")]
    public int VolumeMl { get; set; }

    [Column("collected_at")]
    public DateTime CollectedAt { get; set; }

    [Column("expired_at")]
    public DateTime ExpiredAt { get; set; }

    [Column("status")]
    public BagStatus Status { get; set; } = BagStatus.NEWLY_COLLECTED;

    [MaxLength(255)]
    [Column("discard_reason")]
    public string? DiscardReason { get; set; }

    [MaxLength(150)]
    [Column("external_unit_name")]
    public string? ExternalUnitName { get; set; }

    [MaxLength(100)]
    [Column("external_code")]
    public string? ExternalCode { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(ParentBagId))]
    public BloodBag? ParentBag { get; set; }

    [ForeignKey(nameof(SessionId))]
    public DonationSession? Session { get; set; }

    [ForeignKey(nameof(BagLotId))]
    public BagLot? BagLot { get; set; }

    [ForeignKey(nameof(ComponentTypeId))]
    public BloodComponentType? ComponentType { get; set; }

    [ForeignKey(nameof(LocationId))]
    public StorageLocation? Location { get; set; }

    public ICollection<BloodBag> DerivedBags { get; set; } = new List<BloodBag>();
    public ICollection<BloodTestResult> TestResults { get; set; } = new List<BloodTestResult>();
    public ICollection<BloodAllocation> Allocations { get; set; } = new List<BloodAllocation>();
    public ICollection<BloodDisposalItem> DisposalItems { get; set; } = new List<BloodDisposalItem>();
    public ICollection<BloodBagStatusLog> StatusLogs { get; set; } = new List<BloodBagStatusLog>();
}
