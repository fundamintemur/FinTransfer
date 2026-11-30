using FinTransfer.Domain;
using FinTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTransfer.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");
        builder.HasKey(customer => customer.Id);
        builder.Property(customer => customer.Id).ValueGeneratedNever();

        builder.Property(customer => customer.FirstName).HasMaxLength(FieldLengths.PersonName).IsRequired();
        builder.Property(customer => customer.LastName).HasMaxLength(FieldLengths.PersonName).IsRequired();
        builder.Property(customer => customer.Email).HasMaxLength(FieldLengths.Email).IsRequired();
        builder.Property(customer => customer.PasswordHash).HasMaxLength(FieldLengths.PasswordHash).IsRequired();
        builder.Property(customer => customer.Role)
            .HasConversion<string>()
            .HasMaxLength(FieldLengths.EnumValue)
            .IsRequired();
        builder.Property(customer => customer.IsActive).IsRequired();
        RelationalColumns.Timestamp(builder.Property(customer => customer.CreatedAt));

        builder.HasIndex(customer => customer.Email)
            .IsUnique()
            .HasDatabaseName("IX_Customers_Email");

        builder.Navigation(customer => customer.Accounts)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
