using FinTransfer.API.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTransfer.API.Migrations;

/// <summary>
/// Elle yazılmış ilk migration. Check constraint ve trigger'lar açıkça görülsün diye SQL kullanır.
/// </summary>
[DbContext(typeof(AppDbContext))]
[Migration("20261130000000_InitialCreate")]
public class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE "Customers" (
                "Id" uuid PRIMARY KEY,
                "FirstName" varchar(100) NOT NULL,
                "LastName" varchar(100) NOT NULL,
                "Email" varchar(254) NOT NULL,
                "Phone" varchar(30) NULL,
                "CreatedAt" timestamptz NOT NULL,
                CONSTRAINT "CK_Customers_EmailLower" CHECK ("Email" = lower("Email"))
            );
            CREATE UNIQUE INDEX "IX_Customers_Email" ON "Customers" ("Email");

            CREATE TABLE "Users" (
                "Id" uuid PRIMARY KEY,
                "Email" varchar(254) NOT NULL,
                "PasswordHash" text NOT NULL,
                "Role" varchar(20) NOT NULL,
                "CustomerId" uuid NULL REFERENCES "Customers" ("Id") ON DELETE RESTRICT,
                "CreatedAt" timestamptz NOT NULL,
                CONSTRAINT "CK_Users_Role" CHECK ("Role" IN ('Customer','Admin')),
                CONSTRAINT "CK_Users_EmailLower" CHECK ("Email" = lower("Email"))
            );
            CREATE UNIQUE INDEX "IX_Users_Email" ON "Users" ("Email");
            CREATE UNIQUE INDEX "IX_Users_CustomerId" ON "Users" ("CustomerId");

            CREATE TABLE "Accounts" (
                "Id" uuid PRIMARY KEY,
                "AccountNumber" varchar(16) NOT NULL,
                "CustomerId" uuid NOT NULL REFERENCES "Customers" ("Id") ON DELETE RESTRICT,
                "Currency" varchar(3) NOT NULL,
                "Balance" numeric(18,2) NOT NULL,
                "IsActive" boolean NOT NULL,
                "CreatedAt" timestamptz NOT NULL,
                CONSTRAINT "CK_Accounts_Balance" CHECK ("Balance" >= 0),
                CONSTRAINT "CK_Accounts_Currency" CHECK ("Currency" IN ('TRY','USD','EUR','GBP'))
            );
            CREATE UNIQUE INDEX "IX_Accounts_AccountNumber" ON "Accounts" ("AccountNumber");
            CREATE INDEX "IX_Accounts_CustomerId" ON "Accounts" ("CustomerId");

            CREATE TABLE "Transactions" (
                "Id" uuid PRIMARY KEY,
                "ReferenceNumber" varchar(32) NOT NULL,
                "Type" varchar(20) NOT NULL,
                "Status" varchar(20) NOT NULL,
                "Amount" numeric(18,2) NOT NULL,
                "Currency" varchar(3) NOT NULL,
                "SourceAccountId" uuid NULL REFERENCES "Accounts" ("Id") ON DELETE RESTRICT,
                "DestinationAccountId" uuid NULL REFERENCES "Accounts" ("Id") ON DELETE RESTRICT,
                "Description" varchar(250) NULL,
                "FailureReason" varchar(250) NULL,
                "InitiatedByUserId" uuid NOT NULL REFERENCES "Users" ("Id") ON DELETE RESTRICT,
                "IdempotencyKey" varchar(100) NULL,
                "RequestHash" varchar(64) NULL,
                "CreatedAt" timestamptz NOT NULL,
                CONSTRAINT "CK_Transactions_Amount" CHECK ("Amount" > 0),
                CONSTRAINT "CK_Transactions_Type" CHECK ("Type" IN ('Deposit','Withdraw','Transfer')),
                CONSTRAINT "CK_Transactions_Status" CHECK ("Status" IN ('Completed','Failed')),
                CONSTRAINT "CK_Transactions_FailureReason" CHECK (("Status" = 'Failed') = ("FailureReason" IS NOT NULL)),
                CONSTRAINT "CK_Transactions_Accounts" CHECK (
                    "Status" = 'Failed'
                    OR ("Type" = 'Deposit'  AND "SourceAccountId" IS NULL     AND "DestinationAccountId" IS NOT NULL)
                    OR ("Type" = 'Withdraw' AND "SourceAccountId" IS NOT NULL AND "DestinationAccountId" IS NULL)
                    OR ("Type" = 'Transfer' AND "SourceAccountId" IS NOT NULL AND "DestinationAccountId" IS NOT NULL
                        AND "SourceAccountId" <> "DestinationAccountId"))
            );
            CREATE UNIQUE INDEX "IX_Transactions_ReferenceNumber" ON "Transactions" ("ReferenceNumber");
            CREATE UNIQUE INDEX "IX_Transactions_InitiatedByUserId_IdempotencyKey" ON "Transactions" ("InitiatedByUserId", "IdempotencyKey");
            CREATE INDEX "IX_Transactions_CreatedAt" ON "Transactions" ("CreatedAt");
            CREATE INDEX "IX_Transactions_SourceAccountId" ON "Transactions" ("SourceAccountId");
            CREATE INDEX "IX_Transactions_DestinationAccountId" ON "Transactions" ("DestinationAccountId");

            CREATE TABLE "TransactionEntries" (
                "Id" uuid PRIMARY KEY,
                "TransactionId" uuid NOT NULL REFERENCES "Transactions" ("Id") ON DELETE RESTRICT,
                "AccountId" uuid NOT NULL REFERENCES "Accounts" ("Id") ON DELETE RESTRICT,
                "Direction" varchar(10) NOT NULL,
                "Amount" numeric(18,2) NOT NULL,
                "BalanceAfter" numeric(18,2) NOT NULL,
                CONSTRAINT "CK_Entries_Amount" CHECK ("Amount" > 0),
                CONSTRAINT "CK_Entries_BalanceAfter" CHECK ("BalanceAfter" >= 0),
                CONSTRAINT "CK_Entries_Direction" CHECK ("Direction" IN ('Debit','Credit'))
            );
            CREATE UNIQUE INDEX "IX_TransactionEntries_TransactionId_AccountId" ON "TransactionEntries" ("TransactionId", "AccountId");
            CREATE INDEX "IX_TransactionEntries_AccountId" ON "TransactionEntries" ("AccountId");

            CREATE FUNCTION prevent_financial_record_change() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'Financial records are immutable (% on %)', TG_OP, TG_TABLE_NAME;
            END;
            $$;

            CREATE TRIGGER "TR_Transactions_Immutable" BEFORE UPDATE OR DELETE ON "Transactions"
                FOR EACH ROW EXECUTE FUNCTION prevent_financial_record_change();
            CREATE TRIGGER "TR_Transactions_NoTruncate" BEFORE TRUNCATE ON "Transactions"
                FOR EACH STATEMENT EXECUTE FUNCTION prevent_financial_record_change();
            CREATE TRIGGER "TR_Entries_Immutable" BEFORE UPDATE OR DELETE ON "TransactionEntries"
                FOR EACH ROW EXECUTE FUNCTION prevent_financial_record_change();
            CREATE TRIGGER "TR_Entries_NoTruncate" BEFORE TRUNCATE ON "TransactionEntries"
                FOR EACH STATEMENT EXECUTE FUNCTION prevent_financial_record_change();
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE "TransactionEntries";
            DROP TABLE "Transactions";
            DROP TABLE "Accounts";
            DROP TABLE "Users";
            DROP TABLE "Customers";
            DROP FUNCTION prevent_financial_record_change();
            """);
    }
}
