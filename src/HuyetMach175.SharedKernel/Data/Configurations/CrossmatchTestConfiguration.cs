using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using HuyetMach175.Api.Data.Entities;

namespace HuyetMach175.Api.Data.Configurations;

public class CrossmatchTestConfiguration : IEntityTypeConfiguration<CrossmatchTest>
{
    public void Configure(EntityTypeBuilder<CrossmatchTest> builder)
    {
        builder.HasIndex(c => c.AllocationId);
        builder.HasIndex(c => c.RequestId);
        builder.HasIndex(c => c.BagId);
        builder.HasIndex(c => c.OverallResult);

        builder.Property(c => c.Saline22CResult).HasConversion<string>();
        builder.Property(c => c.Incubation37CResult).HasConversion<string>();
        builder.Property(c => c.AhgGelcardResult).HasConversion<string>();
        builder.Property(c => c.AutoControlResult).HasConversion<string>();
        builder.Property(c => c.OverallResult).HasConversion<string>();

        builder.HasOne(c => c.Allocation)
            .WithMany()
            .HasForeignKey(c => c.AllocationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.Request)
            .WithMany(r => r.CrossmatchTests)
            .HasForeignKey(c => c.RequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.Bag)
            .WithMany()
            .HasForeignKey(c => c.BagId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.Sample)
            .WithMany(s => s.CrossmatchTests)
            .HasForeignKey(c => c.SampleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.PerformedByUser)
            .WithMany()
            .HasForeignKey(c => c.PerformedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.UpdatedByUser)
            .WithMany()
            .HasForeignKey(c => c.UpdatedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
