using FinTransfer.API.Models;
using Microsoft.EntityFrameworkCore;

namespace FinTransfer.API.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<TransactionEntry> TransactionEntries => Set<TransactionEntry>();

    // Şemanın kaynağı Migrations klasörüdür. Buradaki eşleme o şemayla aynı kalmalıdır.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.ToTable("Customers");
            entity.Property(customer => customer.FirstName).HasMaxLength(100);
            entity.Property(customer => customer.LastName).HasMaxLength(100);
            entity.Property(customer => customer.Email).HasMaxLength(254);
            entity.Property(customer => customer.Phone).HasMaxLength(30);
            entity.HasIndex(customer => customer.Email).IsUnique();
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.Property(user => user.Email).HasMaxLength(254);
            entity.Property(user => user.Role).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(user => user.Email).IsUnique();
            entity.HasIndex(user => user.CustomerId).IsUnique();
            entity.HasOne(user => user.Customer).WithMany().HasForeignKey(user => user.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Account>(entity =>
        {
            entity.ToTable("Accounts");
            entity.Property(account => account.AccountNumber).HasMaxLength(16);
            entity.Property(account => account.Currency).HasMaxLength(3);
            // Para alanları numeric(18,2): kuruşa kadar hassas, float gibi yuvarlama hatası yok.
            entity.Property(account => account.Balance).HasPrecision(18, 2);
            entity.HasIndex(account => account.AccountNumber).IsUnique();
            entity.HasIndex(account => account.CustomerId);
            entity.HasOne(account => account.Customer).WithMany(customer => customer.Accounts).HasForeignKey(account => account.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Transaction>(entity =>
        {
            entity.ToTable("Transactions");
            entity.Property(transaction => transaction.ReferenceNumber).HasMaxLength(32);
            entity.Property(transaction => transaction.Type).HasConversion<string>().HasMaxLength(20);
            entity.Property(transaction => transaction.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(transaction => transaction.Amount).HasPrecision(18, 2);
            entity.Property(transaction => transaction.Currency).HasMaxLength(3);
            entity.Property(transaction => transaction.Description).HasMaxLength(250);
            entity.Property(transaction => transaction.FailureReason).HasMaxLength(250);
            entity.Property(transaction => transaction.IdempotencyKey).HasMaxLength(100);
            entity.Property(transaction => transaction.RequestHash).HasMaxLength(64);
            entity.HasIndex(transaction => transaction.ReferenceNumber).IsUnique();
            entity.HasIndex(transaction => new { transaction.InitiatedByUserId, transaction.IdempotencyKey }).IsUnique();
            entity.HasIndex(transaction => transaction.CreatedAt);
            entity.HasOne(transaction => transaction.SourceAccount).WithMany().HasForeignKey(transaction => transaction.SourceAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(transaction => transaction.DestinationAccount).WithMany().HasForeignKey(transaction => transaction.DestinationAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(transaction => transaction.InitiatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TransactionEntry>(entity =>
        {
            entity.ToTable("TransactionEntries");
            entity.Property(entry => entry.Direction).HasConversion<string>().HasMaxLength(10);
            entity.Property(entry => entry.Amount).HasPrecision(18, 2);
            entity.Property(entry => entry.BalanceAfter).HasPrecision(18, 2);
            entity.HasOne(entry => entry.Transaction).WithMany(transaction => transaction.Entries).HasForeignKey(entry => entry.TransactionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(entry => entry.Account).WithMany().HasForeignKey(entry => entry.AccountId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    // Uygulama katmanında ikinci güvence (asıl güvence veritabanı trigger'larıdır).
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var tampered = ChangeTracker.Entries().Any(tracked =>
            tracked.Entity is Transaction or TransactionEntry &&
            tracked.State is EntityState.Modified or EntityState.Deleted);
        if (tampered)
            throw new InvalidOperationException("Finansal kayıtlar değiştirilemez veya silinemez.");
        return base.SaveChangesAsync(cancellationToken);
    }
}
