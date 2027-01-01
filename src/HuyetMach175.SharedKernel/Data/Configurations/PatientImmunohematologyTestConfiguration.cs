using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using HuyetMach175.Api.Data.Entities;

namespace HuyetMach175.Api.Data.Configurations;

public class PatientImmunohematologyTestConfiguration : IEntityTypeConfiguration<PatientImmunohematologyTest>
{
    public void Configure(EntityTypeBuilder<PatientImmunohematologyTest> builder)
    {
        builder.HasIndex(t => new { t.PatientId, t.PerformedAt });
        builder.HasIndex(t => t.SampleId);
        builder.HasIndex(t => t.RequestId);

        builder.Property(t => t.AboForward).HasConversion<string>();
        builder.Property(t => t.AboReverse).HasConversion<string>();
        builder.Property(t => t.ConfirmedBloodType).HasConversion<string>();
        builder.Property(t => t.ConfirmedRh).HasConversion<string>();
        builder.Property(t => t.AntibodyScreenResult).HasConversion<string>();

        builder.HasOne(t => t.Sample)
            .WithMany(s => s.ImmunohematologyTests)
            .HasForeignKey(t => t.SampleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Patient)
            .WithMany(p => p.ImmunohematologyTests)
            .HasForeignKey(t => t.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Request)
            .WithMany()
            .HasForeignKey(t => t.RequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.PerformedByUser)
            .WithMany()
            .HasForeignKey(t => t.PerformedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
