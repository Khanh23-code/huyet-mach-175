using HuyetMach175.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HuyetMach175.Api.Data.Configurations;

public class StorageTemperatureLogConfiguration : IEntityTypeConfiguration<StorageTemperatureLog>
{
    public void Configure(EntityTypeBuilder<StorageTemperatureLog> builder)
    {
        builder.Property(l => l.IsOutOfRange)
            .HasDefaultValue(false);

        builder.HasIndex(l => new { l.LocationId, l.RecordedAt })
            .HasDatabaseName("idx_storage_temp_logs_location_recorded");

        builder.HasOne(l => l.Location)
            .WithMany()
            .HasForeignKey(l => l.LocationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(l => l.RecordedByUser)
            .WithMany()
            .HasForeignKey(l => l.RecordedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
