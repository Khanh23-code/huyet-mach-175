using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("cold_chain_excursion_incidents")]
public class ColdChainExcursionIncident
{
    [Key]
    [Column("incident_id")]
    public Guid IncidentId { get; set; } = Guid.CreateVersion7();

    [Required]
    [MaxLength(30)]
    [Column("incident_code")]
    public string IncidentCode { get; set; } = string.Empty;

    [Column("location_id")]
    public Guid LocationId { get; set; }

    [Column("observed_temperature", TypeName = "numeric(5,2)")]
    public decimal ObservedTemperature { get; set; }

    [Column("started_at")]
    public DateTime StartedAt { get; set; }

    [Column("detected_at")]
    public DateTime DetectedAt { get; set; } = DateTime.UtcNow;

    [Column("affected_bags_count")]
    public int AffectedBagsCount { get; set; }

    [Column("status")]
    public ColdChainIncidentStatus Status { get; set; } = ColdChainIncidentStatus.OPEN;

    [Required]
    [MaxLength(500)]
    [Column("reason")]
    public string Reason { get; set; } = string.Empty;

    [MaxLength(500)]
    [Column("resolution_notes")]
    public string? ResolutionNotes { get; set; }

    [Column("reported_by")]
    public Guid ReportedBy { get; set; }

    [Column("resolved_by")]
    public Guid? ResolvedBy { get; set; }

    [Column("resolved_at")]
    public DateTime? ResolvedAt { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(LocationId))]
    public StorageLocation? Location { get; set; }

    [ForeignKey(nameof(ReportedBy))]
    public User? ReportedByUser { get; set; }

    [ForeignKey(nameof(ResolvedBy))]
    public User? ResolvedByUser { get; set; }
}
