using FinTransfer.Domain;
using FinTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTransfer.Infrastructure.Persistence.Configurations;

internal sealed class TransactionEntryConfiguration : IEntityTypeConfiguration<TransactionEntry>
{
    public void Configure(EntityTypeBuilder<TransactionEntry> builder)
    {
        builder.ToTable("TransactionEntries", table =>
        {
            table.HasCheckConstraint("CK_TransactionEntries_Amount_Positive", "\"Amount\" > 0");
            table.HasCheckConstraint("CK_TransactionEntries_LineNumber_Positive", "\"LineNumber\" > 0");
        });

        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).ValueGeneratedNever();
        builder.Property(entry => entry.Direction)
            .HasConversion<string>()
            .HasMaxLength(FieldLengths.EnumValue)
            .IsRequired();
        RelationalColumns.AsMoney(builder.Property(entry => entry.Amount));
        builder.Property(entry => entry.LineNumber).IsRequired();
        RelationalColumns.Timestamp(builder.Property(entry => entry.CreatedAt));

        builder.HasIndex(entry => new { entry.AccountId, entry.CreatedAt })
            .HasDatabaseName("IX_TransactionEntries_AccountId_CreatedAt");
        builder.HasIndex(entry => new { entry.TransactionId, entry.LineNumber })
            .IsUnique()
            .HasDatabaseName("IX_TransactionEntries_TransactionId_LineNumber");

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(entry => entry.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
