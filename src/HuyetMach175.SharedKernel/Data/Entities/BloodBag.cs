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

    [Column("is_external")]
    public bool IsExternal { get; set; } = false;

    [MaxLength(30)]
    [Column("external_din")]
    public string? ExternalDin { get; set; }

    [MaxLength(20)]
    [Column("external_product_code")]
    public string? ExternalProductCode { get; set; }

    [Column("received_temperature", TypeName = "numeric(5,2)")]
    public decimal? ReceivedTemperature { get; set; }

    [Column("is_confirmatory_typed")]
    public bool IsConfirmatoryTyped { get; set; } = false;

    [Column("confirmatory_typed_by")]
    public Guid? ConfirmatoryTypedBy { get; set; }

    [Column("confirmatory_typed_at")]
    public DateTime? ConfirmatoryTypedAt { get; set; }

    [MaxLength(500)]
    [Column("intake_inspection_note")]
    public string? IntakeInspectionNote { get; set; }

    [MaxLength(20)]
    [Column("din")]
    public string? Din { get; set; }

    [MaxLength(10)]
    [Column("isbt_product_code")]
    public string? IsbtProductCode { get; set; }

    [MaxLength(4)]
    [Column("division_code")]
    public string? DivisionCode { get; set; }

    [Column("anticoagulant_type")]
    public AnticoagulantType? AnticoagulantType { get; set; }

    [Column("label_stage")]
    public LabelStage LabelStage { get; set; } = LabelStage.QUARANTINE;

    [Column("final_label_printed_at")]
    public DateTime? FinalLabelPrintedAt { get; set; }

    [Column("final_label_printed_by")]
    public Guid? FinalLabelPrintedBy { get; set; }

    [Column("release_approved_by")]
    public Guid? ReleaseApprovedBy { get; set; }

    [Column("release_approved_at")]
    public DateTime? ReleaseApprovedAt { get; set; }

    [Column("is_thawed")]
    public bool IsThawed { get; set; } = false;

    [Column("thawed_at")]
    public DateTime? ThawedAt { get; set; }

    [Column("irradiated_at")]
    public DateTime? IrradiatedAt { get; set; }

    [Column("washed_at")]
    public DateTime? WashedAt { get; set; }

    [Column("original_expired_at")]
    public DateTime? OriginalExpiredAt { get; set; }

    [Column("empty_bag_disposed_at")]
    public DateTime? EmptyBagDisposedAt { get; set; }

    [MaxLength(50)]
    [Column("block_reason_code")]
    public string? BlockReasonCode { get; set; }

    [Column("is_tti_blocked")]
    public bool IsTtiBlocked { get; set; } = false;

    [Column("is_lab_confirmed_blood_group")]
    public bool IsLabConfirmedBloodGroup { get; set; } = false;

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

    [ForeignKey(nameof(ConfirmatoryTypedBy))]
    public User? ConfirmatoryTypedByUser { get; set; }

    [ForeignKey(nameof(FinalLabelPrintedBy))]
    public User? FinalLabelPrintedByUser { get; set; }

    [ForeignKey(nameof(ReleaseApprovedBy))]
    public User? ReleaseApprovedByUser { get; set; }

    public ICollection<BloodBag> DerivedBags { get; set; } = new List<BloodBag>();
    public ICollection<BloodTestResult> TestResults { get; set; } = new List<BloodTestResult>();
    public ICollection<BloodAllocation> Allocations { get; set; } = new List<BloodAllocation>();
    public ICollection<BloodDisposalItem> DisposalItems { get; set; } = new List<BloodDisposalItem>();
    public ICollection<BloodBagStatusLog> StatusLogs { get; set; } = new List<BloodBagStatusLog>();
    public ICollection<LabelPrintLog> LabelPrintLogs { get; set; } = new List<LabelPrintLog>();
}
