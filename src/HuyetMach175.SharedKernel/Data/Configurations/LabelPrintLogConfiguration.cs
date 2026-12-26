using HuyetMach175.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HuyetMach175.Api.Data.Configurations;

public class LabelPrintLogConfiguration : IEntityTypeConfiguration<LabelPrintLog>
{
    public void Configure(EntityTypeBuilder<LabelPrintLog> builder)
    {
        builder.Property(l => l.LabelStage)
            .HasConversion<string>();

        builder.Property(l => l.IsReprint)
            .HasDefaultValue(false);

        builder.HasIndex(l => new { l.BagId, l.PrintedAt })
            .HasDatabaseName("idx_label_print_logs_bag_printed");

        builder.HasOne(l => l.BloodBag)
            .WithMany(b => b.LabelPrintLogs)
            .HasForeignKey(l => l.BagId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(l => l.PrintedByUser)
            .WithMany()
            .HasForeignKey(l => l.PrintedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
