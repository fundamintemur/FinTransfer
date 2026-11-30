using FinTransfer.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTransfer.Infrastructure.Persistence;

internal static class RelationalColumns
{
    public static void AsMoney(PropertyBuilder<decimal> property)
    {
        property
            .HasPrecision(Money.Precision, Money.Scale)
            .HasColumnType($"numeric({Money.Precision},{Money.Scale})")
            .IsRequired();
    }

    public static void Timestamp(PropertyBuilder<DateTimeOffset> property)
    {
        property.HasColumnType("timestamp with time zone").IsRequired();
    }

    public static void Timestamp(PropertyBuilder<DateTimeOffset?> property)
    {
        property.HasColumnType("timestamp with time zone");
    }
}
