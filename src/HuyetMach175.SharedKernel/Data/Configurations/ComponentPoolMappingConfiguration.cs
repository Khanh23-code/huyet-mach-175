using HuyetMach175.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HuyetMach175.Api.Data.Configurations;

public class ComponentPoolMappingConfiguration : IEntityTypeConfiguration<ComponentPoolMapping>
{
    public void Configure(EntityTypeBuilder<ComponentPoolMapping> builder)
    {
        builder.HasIndex(m => new { m.PooledBagId, m.SourceBagId })
            .IsUnique()
            .HasDatabaseName("ux_component_pool_mappings_pair");

        builder.HasOne(m => m.PooledBag)
            .WithMany()
            .HasForeignKey(m => m.PooledBagId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(m => m.SourceBag)
            .WithMany()
            .HasForeignKey(m => m.SourceBagId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(m => m.CreatedByUser)
            .WithMany()
            .HasForeignKey(m => m.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
