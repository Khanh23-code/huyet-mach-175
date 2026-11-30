using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuyetMach175.Api.Data.Entities;

[Table("blood_handover_session_items")]
public class BloodHandoverSessionItem
{
    [Key]
    [Column("item_id")]
    public Guid ItemId { get; set; } = Guid.CreateVersion7();

    [Column("handover_session_id")]
    public Guid HandoverSessionId { get; set; }

    [Column("allocation_id")]
    public Guid AllocationId { get; set; }

    [Column("bag_id")]
    public Guid BagId { get; set; }

    [Column("is_scanned_at_dispatch")]
    public bool IsScannedAtDispatch { get; set; } = false;

    [Column("scanned_at")]
    public DateTime? ScannedAt { get; set; }

    [ForeignKey(nameof(HandoverSessionId))]
    public BloodHandoverSession? HandoverSession { get; set; }

    [ForeignKey(nameof(AllocationId))]
    public BloodAllocation? Allocation { get; set; }

    [ForeignKey(nameof(BagId))]
    public BloodBag? Bag { get; set; }
}
