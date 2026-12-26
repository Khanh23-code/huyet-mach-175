using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("donation_sessions")]
public class DonationSession
{
    [Key]
    [Column("session_id")]
    public Guid SessionId { get; set; } = Guid.CreateVersion7();

    [Column("appointment_id")]
    public Guid AppointmentId { get; set; }

    [Column("phlebotomist_id")]
    public Guid? PhlebotomistId { get; set; }

    [Column("target_volume_ml")]
    public TargetVolume TargetVolumeMl { get; set; }

    [Column("actual_volume_ml")]
    public int? ActualVolumeMl { get; set; }

    [MaxLength(500)]
    [Column("collection_incident")]
    public string? CollectionIncident { get; set; }

    [Column("status")]
    public SessionStatus Status { get; set; } = SessionStatus.WAITING_COLLECTION;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("completed_at")]
    public DateTime? CompletedAt { get; set; }

    [Column("needle_in_at")]
    public DateTime? NeedleInAt { get; set; }

    [Column("needle_out_at")]
    public DateTime? NeedleOutAt { get; set; }

    [Column("collection_duration_seconds")]
    public int? CollectionDurationSeconds { get; set; }

    [Column("is_slow_collection_warning")]
    public bool IsSlowCollectionWarning { get; set; } = false;

    [Column("sample_tube_verified")]
    public bool SampleTubeVerified { get; set; } = false;

    [Column("sample_tube_verified_at")]
    public DateTime? SampleTubeVerifiedAt { get; set; }

    [Column("post_donation_reaction_severity")]
    public PostDonationReactionSeverity? PostDonationReactionSeverity { get; set; }

    [MaxLength(500)]
    [Column("post_donation_reaction")]
    public string? PostDonationReaction { get; set; }

    [Column("rest_confirmed_at")]
    public DateTime? RestConfirmedAt { get; set; }

    [Column("rest_confirmed_by")]
    public Guid? RestConfirmedBy { get; set; }

    [Column("certificate_issued_at")]
    public DateTime? CertificateIssuedAt { get; set; }

    [Column("transport_handover_id")]
    public Guid? TransportHandoverId { get; set; }

    [ForeignKey(nameof(AppointmentId))]
    public DonationAppointment? Appointment { get; set; }

    [ForeignKey(nameof(PhlebotomistId))]
    public User? Phlebotomist { get; set; }

    [ForeignKey(nameof(RestConfirmedBy))]
    public User? RestConfirmedByUser { get; set; }

    [ForeignKey(nameof(TransportHandoverId))]
    public TransportHandoverRecord? TransportHandover { get; set; }

    public ICollection<BloodBag> BloodBags { get; set; } = new List<BloodBag>();
}
