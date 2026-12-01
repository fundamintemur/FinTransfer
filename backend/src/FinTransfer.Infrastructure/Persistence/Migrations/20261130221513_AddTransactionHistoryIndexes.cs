using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTransfer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTransactionHistoryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transactions_DestinationAccountId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_SourceAccountId",
                table: "Transactions");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_DestinationAccountId_CreatedAt",
                table: "Transactions",
                columns: new[] { "DestinationAccountId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_SourceAccountId_CreatedAt",
                table: "Transactions",
                columns: new[] { "SourceAccountId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transactions_DestinationAccountId_CreatedAt",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_SourceAccountId_CreatedAt",
                table: "Transactions");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_DestinationAccountId",
                table: "Transactions",
                column: "DestinationAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_SourceAccountId",
                table: "Transactions",
                column: "SourceAccountId");
        }
    }
}
