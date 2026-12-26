using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuyetMach175.Api.Data.Entities;

[Table("storage_temperature_logs")]
public class StorageTemperatureLog
{
    [Key]
    [Column("log_id")]
    public Guid LogId { get; set; } = Guid.CreateVersion7();

    [Column("location_id")]
    public Guid LocationId { get; set; }

    [Column("recorded_temperature", TypeName = "numeric(5,2)")]
    public decimal RecordedTemperature { get; set; }

    [Column("is_out_of_range")]
    public bool IsOutOfRange { get; set; } = false;

    [Column("recorded_by")]
    public Guid RecordedBy { get; set; }

    [Column("recorded_at")]
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(500)]
    [Column("notes")]
    public string? Notes { get; set; }

    [ForeignKey(nameof(LocationId))]
    public StorageLocation? Location { get; set; }

    [ForeignKey(nameof(RecordedBy))]
    public User? RecordedByUser { get; set; }
}
