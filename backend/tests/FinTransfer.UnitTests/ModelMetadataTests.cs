using FinTransfer.Domain;
using FinTransfer.Domain.Entities;
using FinTransfer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace FinTransfer.UnitTests;

public sealed class ModelMetadataTests : IDisposable
{
    private readonly AppDbContext _database = new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(AppDbContextFactory.LocalPostgres)
            .Options);

    [Fact]
    public void Monetary_columns_are_numeric_18_2_and_never_binary_floating_point()
    {
        AssertMoney(typeof(Account), nameof(Account.Balance));
        AssertMoney(typeof(Transaction), nameof(Transaction.Amount));
        AssertMoney(typeof(TransactionEntry), nameof(TransactionEntry.Amount));

        foreach (var property in Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            Assert.NotEqual(typeof(float), property.ClrType);
            Assert.NotEqual(typeof(double), property.ClrType);
        }
    }

    [Fact]
    public void Every_foreign_key_restricts_delete()
    {
        var foreignKeys = Model.GetEntityTypes().SelectMany(entity => entity.GetForeignKeys()).ToArray();

        Assert.NotEmpty(foreignKeys);
        Assert.All(foreignKeys, foreignKey => Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior));
    }

    [Fact]
    public void Natural_keys_and_idempotency_are_unique()
    {
        AssertUnique(typeof(Customer), nameof(Customer.Email));
        AssertUnique(typeof(Account), nameof(Account.AccountNumber));
        AssertUnique(typeof(Transaction), nameof(Transaction.ReferenceNumber));
        AssertUnique(typeof(Transaction), nameof(Transaction.InitiatedByCustomerId), nameof(Transaction.IdempotencyKey));
        AssertUnique(typeof(RefreshToken), nameof(RefreshToken.TokenHash));
        AssertUnique(typeof(TransactionEntry), nameof(TransactionEntry.TransactionId), nameof(TransactionEntry.LineNumber));
    }

    [Fact]
    public void History_query_index_is_account_then_created_at()
    {
        var entity = Entity(typeof(TransactionEntry));
        var index = entity.GetIndexes().Single(candidate =>
            !candidate.IsUnique &&
            candidate.Properties.Select(property => property.Name).SequenceEqual(
                [nameof(TransactionEntry.AccountId), nameof(TransactionEntry.CreatedAt)]));

        Assert.Equal("IX_TransactionEntries_AccountId_CreatedAt", index.GetDatabaseName());

        var transactions = Entity(typeof(Transaction));
        AssertIndex(transactions, "IX_Transactions_SourceAccountId_CreatedAt", nameof(Transaction.SourceAccountId), nameof(Transaction.CreatedAt));
        AssertIndex(transactions, "IX_Transactions_DestinationAccountId_CreatedAt", nameof(Transaction.DestinationAccountId), nameof(Transaction.CreatedAt));
    }

    [Fact]
    public void Check_constraints_protect_balance_amount_and_hashes()
    {
        AssertConstraint(typeof(Account), "CK_Accounts_Balance_NonNegative");
        AssertConstraint(typeof(Transaction), "CK_Transactions_Amount_Positive");
        AssertConstraint(typeof(Transaction), "CK_Transactions_DistinctAccounts");
        AssertConstraint(typeof(Transaction), "CK_Transactions_RequestHash_Sha256");
        AssertConstraint(typeof(TransactionEntry), "CK_TransactionEntries_Amount_Positive");
        AssertConstraint(typeof(RefreshToken), "CK_RefreshTokens_TokenHash_Sha256");
    }

    public void Dispose() => _database.Dispose();

    private void AssertMoney(Type clrType, string propertyName)
    {
        var property = Entity(clrType).FindProperty(propertyName);
        Assert.NotNull(property);
        Assert.Equal(typeof(decimal), property.ClrType);
        Assert.Equal(Money.Precision, property.GetPrecision());
        Assert.Equal(Money.Scale, property.GetScale());
        Assert.Equal($"numeric({Money.Precision},{Money.Scale})", property.GetColumnType());
    }

    private void AssertUnique(Type clrType, params string[] propertyNames)
    {
        var match = Entity(clrType).GetIndexes().SingleOrDefault(index =>
            index.IsUnique &&
            index.Properties.Select(property => property.Name).SequenceEqual(propertyNames));

        Assert.NotNull(match);
    }

    private static void AssertIndex(IEntityType entity, string name, params string[] propertyNames)
    {
        var index = entity.GetIndexes().Single(candidate =>
            candidate.Properties.Select(property => property.Name).SequenceEqual(propertyNames));
        Assert.Equal(name, index.GetDatabaseName());
    }

    private void AssertConstraint(Type clrType, string name)
    {
        var match = Entity(clrType).GetCheckConstraints().SingleOrDefault(constraint => constraint.Name == name);
        Assert.NotNull(match);
    }

    private IModel Model => _database.GetService<IDesignTimeModel>().Model;

    private IEntityType Entity(Type clrType)
    {
        var entity = Model.FindEntityType(clrType);
        Assert.NotNull(entity);
        return entity;
    }
}
