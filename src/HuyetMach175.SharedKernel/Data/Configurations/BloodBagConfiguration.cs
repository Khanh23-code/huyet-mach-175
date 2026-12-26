using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using HuyetMach175.Api.Data.Entities;

namespace HuyetMach175.Api.Data.Configurations;

public class BloodBagConfiguration : IEntityTypeConfiguration<BloodBag>
{
    public void Configure(EntityTypeBuilder<BloodBag> builder)
    {
        builder.HasIndex(bb => bb.Barcode).IsUnique();

        builder.HasIndex(bb => new { bb.ExternalUnitName, bb.ExternalCode })
            .IsUnique()
            .HasDatabaseName("ux_blood_bags_external");

        builder.HasIndex(bb => bb.SessionId)
            .HasDatabaseName("uq_blood_bags_primary_session")
            .HasFilter("session_id IS NOT NULL AND parent_bag_id IS NULL")
            .IsUnique();

        builder.Property<uint>("xmin")
            .IsRowVersion();

        builder.Property(bb => bb.BloodType)
            .HasConversion<string>();

        builder.Property(bb => bb.RhFactor)
            .HasConversion<string>();

        builder.Property(bb => bb.Status)
            .HasConversion<string>();

        builder.Property(bb => bb.AnticoagulantType)
            .HasConversion<string>();

        builder.Property(bb => bb.LabelStage)
            .HasConversion<string>()
            .HasDefaultValue(HuyetMach175.Api.Data.Enums.LabelStage.QUARANTINE);

        builder.Property(bb => bb.IsExternal).HasDefaultValue(false);
        builder.Property(bb => bb.IsConfirmatoryTyped).HasDefaultValue(false);
        builder.Property(bb => bb.IsThawed).HasDefaultValue(false);
        builder.Property(bb => bb.IsTtiBlocked).HasDefaultValue(false);
        builder.Property(bb => bb.IsLabConfirmedBloodGroup).HasDefaultValue(false);

        builder.HasIndex(bb => new { bb.BloodType, bb.RhFactor, bb.ComponentTypeId, bb.Status, bb.ExpiredAt })
            .HasDatabaseName("idx_blood_bags_lookup");

        builder.HasIndex(bb => bb.Din)
            .HasDatabaseName("idx_blood_bags_din");

        builder.HasOne(bb => bb.ParentBag)
            .WithMany(bb => bb.DerivedBags)
            .HasForeignKey(bb => bb.ParentBagId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(bb => bb.Location)
            .WithMany(l => l.BloodBags)
            .HasForeignKey(bb => bb.LocationId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(bb => bb.BagLot)
            .WithMany(bl => bl.BloodBags)
            .HasForeignKey(bb => bb.BagLotId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(bb => bb.ConfirmatoryTypedByUser)
            .WithMany()
            .HasForeignKey(bb => bb.ConfirmatoryTypedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(bb => bb.FinalLabelPrintedByUser)
            .WithMany()
            .HasForeignKey(bb => bb.FinalLabelPrintedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(bb => bb.ReleaseApprovedByUser)
            .WithMany()
            .HasForeignKey(bb => bb.ReleaseApprovedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
