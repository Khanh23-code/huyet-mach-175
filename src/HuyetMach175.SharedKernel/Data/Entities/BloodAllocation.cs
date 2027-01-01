using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("blood_allocations")]
public class BloodAllocation
{
    [Key]
    [Column("allocation_id")]
    public Guid AllocationId { get; set; } = Guid.CreateVersion7();

    [Column("request_id")]
    public Guid RequestId { get; set; }

    [Column("bag_id")]
    public Guid BagId { get; set; }

    [Column("reserved_by")]
    public Guid ReservedBy { get; set; }

    [Column("reserved_at")]
    public DateTime ReservedAt { get; set; } = DateTime.UtcNow;

    [Column("reservation_expires_at")]
    public DateTime? ReservationExpiresAt { get; set; }

    [Column("expiry_warning_notified_at")]
    public DateTime? ExpiryWarningNotifiedAt { get; set; }

    [Column("crossmatch_id")]
    public Guid? CrossmatchId { get; set; }

    [Column("issued_by")]
    public Guid? IssuedBy { get; set; }

    [Column("received_by")]
    public Guid? ReceivedBy { get; set; }

    [Column("issued_at")]
    public DateTime? IssuedAt { get; set; }

    [Column("status")]
    public AllocationStatus Status { get; set; } = AllocationStatus.RESERVED;

    [ForeignKey(nameof(RequestId))]
    public BloodRequest? Request { get; set; }

    [ForeignKey(nameof(BagId))]
    public BloodBag? Bag { get; set; }

    [ForeignKey(nameof(ReservedBy))]
    public User? ReservedByUser { get; set; }

    [ForeignKey(nameof(IssuedBy))]
    public User? IssuedByUser { get; set; }

    [ForeignKey(nameof(ReceivedBy))]
    public User? ReceivedByUser { get; set; }

    [ForeignKey(nameof(CrossmatchId))]
    public CrossmatchTest? Crossmatch { get; set; }

    public ICollection<BloodReturn> BloodReturns { get; set; } = new List<BloodReturn>();
}
