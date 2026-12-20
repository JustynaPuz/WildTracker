using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WildTracker.Domain.Entities;

namespace WildTracker.Infrastructure.Persistence.Configurations;

public class SightingReportConfiguration : IEntityTypeConfiguration<SightingReport>
{
    public void Configure(EntityTypeBuilder<SightingReport> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.AnimalId).IsRequired();
        builder.Property(x => x.ReportedByUserId).IsRequired();
        builder.Property(x => x.ObservedAtUtc).IsRequired();

        builder.Property(x => x.ReportType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(50);

        // an update or delete succeeds only if the status is still the one that was read,
        // so two parallel reviews of the same report cannot both succeed
        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsConcurrencyToken();

        builder.Property(x => x.Source)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(50);

        builder.Property(x => x.Description)
            .HasMaxLength(2000);

        builder.OwnsOne(x => x.Location, location =>
        {
            location.OwnsOne(l => l.Coordinates, coord =>
            {
                coord.Property(c => c.Latitude)
                    .IsRequired()
                    .HasColumnName("Latitude");

                coord.Property(c => c.Longitude)
                    .IsRequired()
                    .HasColumnName("Longitude");
            });

            location.Property(l => l.Region)
                .HasMaxLength(100)
                .HasColumnName("Region");

            location.Property(l => l.ForestDistrict)
                .HasMaxLength(100)
                .HasColumnName("ForestDistrict");
        });

        builder.HasMany<ObservationNote>()
            .WithOne()
            .HasForeignKey(n => n.SightingReportId)
            .OnDelete(DeleteBehavior.Cascade);

        // an animal or a user that has reports cannot be deleted
        builder.HasOne<Animal>()
            .WithMany()
            .HasForeignKey(x => x.AnimalId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.ReportedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // serves "latest reports of an animal" and the per-animal filters
        builder.HasIndex(x => new { x.AnimalId, x.ObservedAtUtc });
        builder.HasIndex(x => x.ReportedByUserId);
        builder.HasIndex(x => x.ObservedAtUtc);
        builder.HasIndex(x => x.Status);
    }
}
