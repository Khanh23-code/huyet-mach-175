using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using HuyetMach175.Api.Data.Entities;

namespace HuyetMach175.Api.Data.Configurations;

public class PatientBloodSampleConfiguration : IEntityTypeConfiguration<PatientBloodSample>
{
    public void Configure(EntityTypeBuilder<PatientBloodSample> builder)
    {
        builder.HasIndex(s => s.SampleCode).IsUnique();
        builder.HasIndex(s => new { s.PatientId, s.ReceivedAt });
        builder.HasIndex(s => s.RequestId);

        builder.Property(s => s.Condition).HasConversion<string>();

        builder.HasOne(s => s.Patient)
            .WithMany(p => p.BloodSamples)
            .HasForeignKey(s => s.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.Request)
            .WithMany(r => r.PatientBloodSamples)
            .HasForeignKey(s => s.RequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.ReceivedByUser)
            .WithMany()
            .HasForeignKey(s => s.ReceivedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
