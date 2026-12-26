using HuyetMach175.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HuyetMach175.Api.Data.Configurations;

public class StockCountItemConfiguration : IEntityTypeConfiguration<StockCountItem>
{
    public void Configure(EntityTypeBuilder<StockCountItem> builder)
    {
        builder.HasIndex(i => new { i.StockCountId, i.Barcode })
            .IsUnique()
            .HasDatabaseName("ux_stock_count_items_session_barcode");

        builder.Property(i => i.MatchStatus)
            .HasConversion<string>();

        builder.HasOne(i => i.BloodBag)
            .WithMany()
            .HasForeignKey(i => i.BagId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(i => i.ExpectedLocation)
            .WithMany()
            .HasForeignKey(i => i.ExpectedLocationId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(i => i.ActualLocation)
            .WithMany()
            .HasForeignKey(i => i.ActualLocationId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(i => i.ScannedByUser)
            .WithMany()
            .HasForeignKey(i => i.ScannedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
