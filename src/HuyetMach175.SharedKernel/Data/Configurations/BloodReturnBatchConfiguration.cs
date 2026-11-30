using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using HuyetMach175.Api.Data.Entities;

namespace HuyetMach175.Api.Data.Configurations;

public class BloodReturnBatchConfiguration : IEntityTypeConfiguration<BloodReturnBatch>
{
    public void Configure(EntityTypeBuilder<BloodReturnBatch> builder)
    {
        builder.HasIndex(b => b.BatchCode).IsUnique();

        builder.Property(b => b.Status).HasConversion<string>();

        builder.HasIndex(b => new { b.DepartmentId, b.Status })
            .HasDatabaseName("idx_blood_return_batches_dept_status");

        builder.HasOne(b => b.Department)
            .WithMany()
            .HasForeignKey(b => b.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.CreatedByUser)
            .WithMany()
            .HasForeignKey(b => b.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.DispatchedByUser)
            .WithMany()
            .HasForeignKey(b => b.DispatchedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.ReceivedByUser)
            .WithMany()
            .HasForeignKey(b => b.ReceivedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
