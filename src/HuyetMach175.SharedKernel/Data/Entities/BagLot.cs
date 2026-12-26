using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("bag_lots")]
public class BagLot
{
    [Key]
    [Column("bag_lot_id")]
    public Guid BagLotId { get; set; } = Guid.CreateVersion7();

    [Required]
    [MaxLength(50)]
    [Column("lot_number")]
    public string LotNumber { get; set; } = string.Empty;

    [Column("bag_type")]
    public BagType BagType { get; set; } = BagType.TRIPLE;

    [Column("anticoagulant_type")]
    public AnticoagulantType AnticoagulantType { get; set; } = AnticoagulantType.CPDA_1;

    [Column("expiry_date")]
    public DateOnly ExpiryDate { get; set; }

    [Required]
    [MaxLength(150)]
    [Column("manufacturer")]
    public string Manufacturer { get; set; } = string.Empty;

    [MaxLength(500)]
    [Column("notes")]
    public string? Notes { get; set; }

    [Column("is_active")]
    public bool IsActive { get; set; } = true;

    [Column("created_by")]
    public Guid? CreatedBy { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(CreatedBy))]
    public User? CreatedByUser { get; set; }

    public ICollection<BloodBag> BloodBags { get; set; } = new List<BloodBag>();
}
