using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseManager.SubmissionApi.Migrations
{
    /// <inheritdoc />
    public partial class AddReceiptFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "OccurredAt",
                table: "Expenses",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceiptS3Key",
                table: "Expenses",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasReceipt",
                table: "Expenses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsVerified",
                table: "Expenses",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerificationNotes",
                table: "Expenses",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VerifiedAt",
                table: "Expenses",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OccurredAt",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "ReceiptS3Key",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "HasReceipt",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "IsVerified",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "VerificationNotes",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "VerifiedAt",
                table: "Expenses");
        }
    }
}

