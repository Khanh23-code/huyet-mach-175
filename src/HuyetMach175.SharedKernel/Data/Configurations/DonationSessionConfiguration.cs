using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using HuyetMach175.Api.Data.Entities;

namespace HuyetMach175.Api.Data.Configurations;

public class DonationSessionConfiguration : IEntityTypeConfiguration<DonationSession>
{
    public void Configure(EntityTypeBuilder<DonationSession> builder)
    {
        builder.HasIndex(s => s.AppointmentId).IsUnique();

        builder.Property(s => s.TargetVolumeMl)
            .HasConversion<string>();

        builder.Property(s => s.Status)
            .HasConversion<string>();

        builder.Property(s => s.PostDonationReactionSeverity)
            .HasConversion<string>();

        builder.Property(s => s.IsSlowCollectionWarning)
            .HasDefaultValue(false);

        builder.Property(s => s.SampleTubeVerified)
            .HasDefaultValue(false);

        builder.Property<uint>("xmin")
            .IsRowVersion();

        builder.HasOne(s => s.Appointment)
            .WithOne(da => da.DonationSession)
            .HasForeignKey<DonationSession>(s => s.AppointmentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.Phlebotomist)
            .WithMany(u => u.PhlebotomistSessions)
            .HasForeignKey(s => s.PhlebotomistId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.RestConfirmedByUser)
            .WithMany()
            .HasForeignKey(s => s.RestConfirmedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.TransportHandover)
            .WithMany(th => th.Sessions)
            .HasForeignKey(s => s.TransportHandoverId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
