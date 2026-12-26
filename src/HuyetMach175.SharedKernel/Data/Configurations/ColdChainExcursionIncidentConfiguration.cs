using HuyetMach175.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HuyetMach175.Api.Data.Configurations;

public class ColdChainExcursionIncidentConfiguration : IEntityTypeConfiguration<ColdChainExcursionIncident>
{
    public void Configure(EntityTypeBuilder<ColdChainExcursionIncident> builder)
    {
        builder.HasIndex(i => i.IncidentCode)
            .IsUnique()
            .HasDatabaseName("ux_cold_chain_incidents_code");

        builder.HasIndex(i => new { i.LocationId, i.Status })
            .HasDatabaseName("idx_cold_chain_incidents_location_status");

        builder.Property(i => i.Status)
            .HasConversion<string>();

        builder.HasOne(i => i.Location)
            .WithMany()
            .HasForeignKey(i => i.LocationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(i => i.ReportedByUser)
            .WithMany()
            .HasForeignKey(i => i.ReportedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(i => i.ResolvedByUser)
            .WithMany()
            .HasForeignKey(i => i.ResolvedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
