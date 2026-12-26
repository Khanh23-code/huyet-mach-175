using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuyetMach175.Api.Data.Entities;

[Table("component_pool_mappings")]
public class ComponentPoolMapping
{
    [Key]
    [Column("mapping_id")]
    public Guid MappingId { get; set; } = Guid.CreateVersion7();

    [Column("pooled_bag_id")]
    public Guid PooledBagId { get; set; }

    [Column("source_bag_id")]
    public Guid SourceBagId { get; set; }

    [Column("contributed_volume_ml")]
    public int ContributedVolumeMl { get; set; }

    [Column("created_by")]
    public Guid? CreatedBy { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(PooledBagId))]
    public BloodBag? PooledBag { get; set; }

    [ForeignKey(nameof(SourceBagId))]
    public BloodBag? SourceBag { get; set; }

    [ForeignKey(nameof(CreatedBy))]
    public User? CreatedByUser { get; set; }
}
