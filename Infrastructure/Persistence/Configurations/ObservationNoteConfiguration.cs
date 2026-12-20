using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WildTracker.Domain.Entities;

namespace WildTracker.Infrastructure.Persistence.Configurations;

public class ObservationNoteConfiguration : IEntityTypeConfiguration<ObservationNote>
{
    public void Configure(EntityTypeBuilder<ObservationNote> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.SightingReportId).IsRequired();
        builder.Property(x => x.AuthorUserId).IsRequired();

        builder.Property(x => x.Content)
            .IsRequired()
            .HasMaxLength(1000);

        builder.HasIndex(x => x.SightingReportId);
        builder.HasIndex(x => x.AuthorUserId);

        // a user who wrote notes cannot be deleted (users are deactivated instead)
        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
