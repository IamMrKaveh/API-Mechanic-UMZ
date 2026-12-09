using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261209014127_RenamePaymentManualReviewFlag : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "IsVerificationInProgress",
            table: "PaymentTransactions",
            newName: "RequiresManualReview");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "RequiresManualReview",
            table: "PaymentTransactions",
            newName: "IsVerificationInProgress");
    }
}
