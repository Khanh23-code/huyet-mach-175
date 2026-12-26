using HuyetMach175.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HuyetMach175.Api.Data.Configurations;

public class TransportHandoverRecordConfiguration : IEntityTypeConfiguration<TransportHandoverRecord>
{
    public void Configure(EntityTypeBuilder<TransportHandoverRecord> builder)
    {
        builder.HasIndex(t => t.HandoverCode)
            .IsUnique()
            .HasDatabaseName("ux_transport_handover_records_code");

        builder.HasIndex(t => new { t.Status, t.DispatchedAt })
            .HasDatabaseName("idx_transport_handover_status_dispatched");

        builder.Property(t => t.TemperatureMode)
            .HasConversion<string>();

        builder.Property(t => t.Status)
            .HasConversion<string>();

        builder.HasOne(t => t.Campaign)
            .WithMany()
            .HasForeignKey(t => t.CampaignId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(t => t.DispatchedByUser)
            .WithMany()
            .HasForeignKey(t => t.DispatchedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.ReceivedByUser)
            .WithMany()
            .HasForeignKey(t => t.ReceivedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
