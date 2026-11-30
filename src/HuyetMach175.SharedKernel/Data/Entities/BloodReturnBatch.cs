using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Api.Data.Entities;

[Table("blood_return_batches")]
public class BloodReturnBatch
{
    [Key]
    [Column("return_batch_id")]
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// Mã barcode lô hoàn trả duy nhất (định dạng chuẩn: LOT-RT-yyyyMMdd-XXXX).
    /// </summary>
    [Required]
    [MaxLength(30)]
    [Column("batch_code")]
    public string BatchCode { get; set; } = string.Empty;

    [Column("department_id")]
    public Guid DepartmentId { get; set; }

    [Column("status")]
    public ReturnBatchStatus Status { get; set; } = ReturnBatchStatus.PREPARING;

    [Column("created_by_user_id")]
    public Guid? CreatedByUserId { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("dispatched_by_user_id")]
    public Guid? DispatchedByUserId { get; set; }

    [Column("dispatched_at")]
    public DateTime? DispatchedAt { get; set; }

    [Column("received_by_user_id")]
    public Guid? ReceivedByUserId { get; set; }

    [Column("received_at")]
    public DateTime? ReceivedAt { get; set; }

    [Column("completed_at")]
    public DateTime? CompletedAt { get; set; }

    [MaxLength(500)]
    [Column("notes")]
    public string? Notes { get; set; }

    [ForeignKey(nameof(DepartmentId))]
    public Department? Department { get; set; }

    [ForeignKey(nameof(CreatedByUserId))]
    public User? CreatedByUser { get; set; }

    [ForeignKey(nameof(DispatchedByUserId))]
    public User? DispatchedByUser { get; set; }

    [ForeignKey(nameof(ReceivedByUserId))]
    public User? ReceivedByUser { get; set; }

    public ICollection<BloodReturn> Returns { get; set; } = new List<BloodReturn>();
}
