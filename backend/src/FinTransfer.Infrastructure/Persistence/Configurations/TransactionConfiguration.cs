using FinTransfer.Domain;
using FinTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTransfer.Infrastructure.Persistence.Configurations;

internal sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable("Transactions", table =>
        {
            table.HasCheckConstraint("CK_Transactions_Amount_Positive", "\"Amount\" > 0");
            table.HasCheckConstraint(
                "CK_Transactions_DistinctAccounts",
                "\"SourceAccountId\" <> \"DestinationAccountId\"");
            table.HasCheckConstraint(
                "CK_Transactions_IdempotencyKey_NotBlank",
                "char_length(\"IdempotencyKey\") > 0");
            table.HasCheckConstraint(
                "CK_Transactions_RequestHash_Sha256",
                "char_length(\"RequestHash\") = 64");
        });

        builder.HasKey(transaction => transaction.Id);
        builder.Property(transaction => transaction.Id).ValueGeneratedNever();
        builder.Property(transaction => transaction.ReferenceNumber)
            .HasMaxLength(FieldLengths.ReferenceNumber)
            .IsRequired();
        builder.Property(transaction => transaction.Type)
            .HasConversion<string>()
            .HasMaxLength(FieldLengths.EnumValue)
            .IsRequired();
        builder.Property(transaction => transaction.Status)
            .HasConversion<string>()
            .HasMaxLength(FieldLengths.EnumValue)
            .IsRequired();
        RelationalColumns.AsMoney(builder.Property(transaction => transaction.Amount));
        builder.Property(transaction => transaction.IdempotencyKey)
            .HasMaxLength(FieldLengths.IdempotencyKey)
            .IsRequired();
        builder.Property(transaction => transaction.RequestHash)
            .HasMaxLength(FieldLengths.Sha256Hex)
            .IsRequired();
        builder.Property(transaction => transaction.FailureCode).HasMaxLength(FieldLengths.FailureCode);
        builder.Property(transaction => transaction.FailureMessage).HasMaxLength(FieldLengths.FailureMessage);
        RelationalColumns.Timestamp(builder.Property(transaction => transaction.CreatedAt));

        builder.HasIndex(transaction => transaction.ReferenceNumber)
            .IsUnique()
            .HasDatabaseName("IX_Transactions_ReferenceNumber");
        builder.HasIndex(transaction => new { transaction.InitiatedByCustomerId, transaction.IdempotencyKey })
            .IsUnique()
            .HasDatabaseName("IX_Transactions_InitiatedByCustomerId_IdempotencyKey");
        builder.HasIndex(transaction => new { transaction.InitiatedByCustomerId, transaction.CreatedAt })
            .HasDatabaseName("IX_Transactions_InitiatedByCustomerId_CreatedAt");
        builder.HasIndex(transaction => new { transaction.SourceAccountId, transaction.CreatedAt })
            .HasDatabaseName("IX_Transactions_SourceAccountId_CreatedAt");
        builder.HasIndex(transaction => new { transaction.DestinationAccountId, transaction.CreatedAt })
            .HasDatabaseName("IX_Transactions_DestinationAccountId_CreatedAt");

        builder.HasOne<Customer>()
            .WithMany()
            .HasForeignKey(transaction => transaction.InitiatedByCustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(transaction => transaction.SourceAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(transaction => transaction.DestinationAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(transaction => transaction.Entries)
            .WithOne()
            .HasForeignKey(entry => entry.TransactionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(transaction => transaction.Entries)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
