using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using HuyetMach175.Api.Data.Entities;

namespace HuyetMach175.Api.Data.Configurations;

public class StorageLocationConfiguration : IEntityTypeConfiguration<StorageLocation>
{
    public void Configure(EntityTypeBuilder<StorageLocation> builder)
    {
        builder.Property(sl => sl.Zone)
            .HasConversion<string>();

        builder.HasIndex(sl => sl.Zone)
            .HasDatabaseName("idx_storage_locations_zone");

        builder.ToTable(t => t.HasCheckConstraint(
            "ck_storage_locations_max_capacity_positive",
            "max_capacity IS NULL OR max_capacity > 0"));
    }
}
