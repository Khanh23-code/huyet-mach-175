using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("transport_handover_records")]
public class TransportHandoverRecord
{
    [Key]
    [Column("transport_handover_id")]
    public Guid TransportHandoverId { get; set; } = Guid.CreateVersion7();

    [Required]
    [MaxLength(30)]
    [Column("handover_code")]
    public string HandoverCode { get; set; } = string.Empty;

    [Column("campaign_id")]
    public Guid? CampaignId { get; set; }

    [Required]
    [MaxLength(50)]
    [Column("box_code")]
    public string BoxCode { get; set; } = string.Empty;

    [Column("temperature_mode")]
    public TransportTemperatureMode TemperatureMode { get; set; } = TransportTemperatureMode.COLD_2_TO_6;

    [Column("dispatched_temperature_celsius", TypeName = "numeric(4,1)")]
    public decimal DispatchedTemperatureCelsius { get; set; }

    [Column("status")]
    public TransportHandoverStatus Status { get; set; } = TransportHandoverStatus.DISPATCHED;

    [Column("dispatched_by")]
    public Guid DispatchedBy { get; set; }

    [Column("dispatched_at")]
    public DateTime DispatchedAt { get; set; } = DateTime.UtcNow;

    [Column("received_by")]
    public Guid? ReceivedBy { get; set; }

    [Column("received_at")]
    public DateTime? ReceivedAt { get; set; }

    [Column("received_temperature_celsius", TypeName = "numeric(4,1)")]
    public decimal? ReceivedTemperatureCelsius { get; set; }

    [MaxLength(500)]
    [Column("notes")]
    public string? Notes { get; set; }

    [ForeignKey(nameof(CampaignId))]
    public DonationCampaign? Campaign { get; set; }

    [ForeignKey(nameof(DispatchedBy))]
    public User? DispatchedByUser { get; set; }

    [ForeignKey(nameof(ReceivedBy))]
    public User? ReceivedByUser { get; set; }

    public ICollection<DonationSession> Sessions { get; set; } = new List<DonationSession>();
}
