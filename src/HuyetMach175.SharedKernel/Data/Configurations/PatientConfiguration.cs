using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using HuyetMach175.Api.Data.Entities;

namespace HuyetMach175.Api.Data.Configurations;

public class PatientConfiguration : IEntityTypeConfiguration<Patient>
{
    public void Configure(EntityTypeBuilder<Patient> builder)
    {
        builder.HasIndex(p => p.PatientCode).IsUnique();
        builder.HasIndex(p => p.FullName);

        builder.Property(p => p.ConfirmedBloodType).HasConversion<string>();
        builder.Property(p => p.ConfirmedRh).HasConversion<string>();
    }
}
