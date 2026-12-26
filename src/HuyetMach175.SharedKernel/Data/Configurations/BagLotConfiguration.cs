using HuyetMach175.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HuyetMach175.Api.Data.Configurations;

public class BagLotConfiguration : IEntityTypeConfiguration<BagLot>
{
    public void Configure(EntityTypeBuilder<BagLot> builder)
    {
        builder.HasIndex(bl => bl.LotNumber)
            .IsUnique()
            .HasDatabaseName("ux_bag_lots_lot_number");

        builder.HasIndex(bl => new { bl.IsActive, bl.ExpiryDate })
            .HasDatabaseName("idx_bag_lots_active_expiry");

        builder.Property(bl => bl.BagType)
            .HasConversion<string>();

        builder.Property(bl => bl.AnticoagulantType)
            .HasConversion<string>();

        builder.Property(bl => bl.IsActive)
            .HasDefaultValue(true);

        builder.HasOne(bl => bl.CreatedByUser)
            .WithMany()
            .HasForeignKey(bl => bl.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
