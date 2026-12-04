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
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Customer>(e =>
        {
            e.ToTable("Customers");
            e.Property(x => x.FirstName).HasMaxLength(100);
            e.Property(x => x.LastName).HasMaxLength(100);
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.Phone).HasMaxLength(30);
            e.HasIndex(x => x.Email).IsUnique();
        });

        model.Entity<User>(e =>
        {
            e.ToTable("Users");
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.CustomerId).IsUnique();
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<Account>(e =>
        {
            e.ToTable("Accounts");
            e.Property(x => x.AccountNumber).HasMaxLength(16);
            e.Property(x => x.Currency).HasMaxLength(3);
            // Para alanları numeric(18,2): kuruşa kadar hassas, float gibi yuvarlama hatası yok.
            e.Property(x => x.Balance).HasPrecision(18, 2);
            e.HasIndex(x => x.AccountNumber).IsUnique();
            e.HasIndex(x => x.CustomerId);
            e.HasOne(x => x.Customer).WithMany(c => c.Accounts).HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<Transaction>(e =>
        {
            e.ToTable("Transactions");
            e.Property(x => x.ReferenceNumber).HasMaxLength(32);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Description).HasMaxLength(250);
            e.Property(x => x.FailureReason).HasMaxLength(250);
            e.Property(x => x.IdempotencyKey).HasMaxLength(100);
            e.Property(x => x.RequestHash).HasMaxLength(64);
            e.HasIndex(x => x.ReferenceNumber).IsUnique();
            e.HasIndex(x => new { x.InitiatedByUserId, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => x.CreatedAt);
            e.HasOne(x => x.SourceAccount).WithMany().HasForeignKey(x => x.SourceAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DestinationAccount).WithMany().HasForeignKey(x => x.DestinationAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.InitiatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<TransactionEntry>(e =>
        {
            e.ToTable("TransactionEntries");
            e.Property(x => x.Direction).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.BalanceAfter).HasPrecision(18, 2);
            e.HasOne(x => x.Transaction).WithMany(t => t.Entries).HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    // Uygulama katmanında ikinci güvence (asıl güvence veritabanı trigger'larıdır).
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var tampered = ChangeTracker.Entries().Any(x =>
            x.Entity is Transaction or TransactionEntry &&
            x.State is EntityState.Modified or EntityState.Deleted);
        if (tampered)
            throw new InvalidOperationException("Finansal kayıtlar değiştirilemez veya silinemez.");
        return base.SaveChangesAsync(cancellationToken);
    }
}
