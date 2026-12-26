using HuyetMach175.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HuyetMach175.Api.Data.Configurations;

public class StockCountSessionConfiguration : IEntityTypeConfiguration<StockCountSession>
{
    public void Configure(EntityTypeBuilder<StockCountSession> builder)
    {
        builder.HasIndex(s => s.SessionCode)
            .IsUnique()
            .HasDatabaseName("ux_stock_count_sessions_code");

        builder.HasIndex(s => new { s.Status, s.StartedAt })
            .HasDatabaseName("idx_stock_count_sessions_status_started");

        builder.Property(s => s.Status)
            .HasConversion<string>();

        builder.HasOne(s => s.Location)
            .WithMany()
            .HasForeignKey(s => s.LocationId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(s => s.StartedByUser)
            .WithMany()
            .HasForeignKey(s => s.StartedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.CompletedByUser)
            .WithMany()
            .HasForeignKey(s => s.CompletedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(s => s.Items)
            .WithOne(i => i.StockCountSession)
            .HasForeignKey(i => i.StockCountId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
