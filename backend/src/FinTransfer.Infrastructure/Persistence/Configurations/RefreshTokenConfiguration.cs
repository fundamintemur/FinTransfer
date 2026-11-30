using FinTransfer.Domain;
using FinTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTransfer.Infrastructure.Persistence.Configurations;

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens", table =>
        {
            table.HasCheckConstraint(
                "CK_RefreshTokens_TokenHash_Sha256",
                "char_length(\"TokenHash\") = 64");
        });

        builder.HasKey(token => token.Id);
        builder.Property(token => token.Id).ValueGeneratedNever();
        builder.Property(token => token.TokenHash).HasMaxLength(FieldLengths.Sha256Hex).IsRequired();
        builder.Property(token => token.ReplacedByTokenHash).HasMaxLength(FieldLengths.Sha256Hex);
        RelationalColumns.Timestamp(builder.Property(token => token.ExpiresAt));
        RelationalColumns.Timestamp(builder.Property(token => token.CreatedAt));
        RelationalColumns.Timestamp(builder.Property(token => token.RevokedAt));

        builder.HasIndex(token => token.TokenHash)
            .IsUnique()
            .HasDatabaseName("IX_RefreshTokens_TokenHash");

        builder.HasOne<Customer>()
            .WithMany()
            .HasForeignKey(token => token.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
