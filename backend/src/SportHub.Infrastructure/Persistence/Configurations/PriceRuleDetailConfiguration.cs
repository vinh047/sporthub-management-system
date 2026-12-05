using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportHub.Domain.Entities.Facility;

namespace SportHub.Infrastructure.Persistence.Configurations;

public class PriceRuleDetailConfiguration : IEntityTypeConfiguration<PriceRuleDetail>
{
    public void Configure(EntityTypeBuilder<PriceRuleDetail> builder)
    {
        builder.HasIndex(rule => new { rule.PolicyId, rule.TimeSlotId }).IsUnique();
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_PriceRuleDetails_HourlyRate_Positive",
            "[HourlyRate] > 0"));
        builder.Property(rule => rule.HourlyRate).HasPrecision(18, 2);
    }
}
