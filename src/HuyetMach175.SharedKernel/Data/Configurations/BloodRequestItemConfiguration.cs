using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using HuyetMach175.Api.Data.Entities;

namespace HuyetMach175.Api.Data.Configurations;

public class BloodRequestItemConfiguration : IEntityTypeConfiguration<BloodRequestItem>
{
    public void Configure(EntityTypeBuilder<BloodRequestItem> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint(
                "ck_blood_request_items_units_non_negative",
                "requested_units >= 0 AND allocated_units >= 0");

            t.HasCheckConstraint(
                "ck_blood_request_items_volume_valid",
                "requested_volume_ml > 0 AND allocated_volume_ml >= 0");
        });

        builder.Property(item => item.RequestedVolumeMl)
            .HasDefaultValue(250);

        builder.Property(item => item.AllocatedVolumeMl)
            .HasDefaultValue(0);

        builder.Property(item => item.IsFulfilledWithinTolerance)
            .HasDefaultValue(false);

        builder.HasOne(item => item.Request)
            .WithMany(req => req.Items)
            .HasForeignKey(item => item.RequestId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(item => item.ComponentType)
            .WithMany(bct => bct.RequestItems)
            .HasForeignKey(item => item.ComponentTypeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
