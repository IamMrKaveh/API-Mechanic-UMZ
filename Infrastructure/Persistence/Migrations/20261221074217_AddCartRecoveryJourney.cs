using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261221074217_AddCartRecoveryJourney : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "EmailConsent",
            table: "NotificationPreferences",
            type: "boolean",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<bool>(
            name: "SmsConsent",
            table: "NotificationPreferences",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "WebPushConsent",
            table: "NotificationPreferences",
            type: "boolean",
            nullable: false,
            defaultValue: true);

        migrationBuilder.CreateTable(
            name: "CartRecoveryJourneys",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CartId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                NotifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                SmsSentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                SmsSkippedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DiscountIssuedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DiscountCodeId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CartRecoveryJourneys", x => x.Id);
                table.ForeignKey(
                    name: "FK_CartRecoveryJourneys_Carts_CartId",
                    column: x => x.CartId,
                    principalTable: "Carts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CartRecoveryJourneys_DiscountCodes_DiscountCodeId",
                    column: x => x.DiscountCodeId,
                    principalTable: "DiscountCodes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_CartRecoveryJourneys_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CartRecoveryJourneys_CartId_Active",
            table: "CartRecoveryJourneys",
            column: "CartId",
            unique: true,
            filter: "\"Status\" = 'Active'");

        migrationBuilder.CreateIndex(
            name: "IX_CartRecoveryJourneys_CartId_Status",
            table: "CartRecoveryJourneys",
            columns: new[] { "CartId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_CartRecoveryJourneys_DiscountCodeId",
            table: "CartRecoveryJourneys",
            column: "DiscountCodeId");

        migrationBuilder.CreateIndex(
            name: "IX_CartRecoveryJourneys_Status",
            table: "CartRecoveryJourneys",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_CartRecoveryJourneys_UserId_CreatedAt",
            table: "CartRecoveryJourneys",
            columns: new[] { "UserId", "CreatedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CartRecoveryJourneys");

        migrationBuilder.DropColumn(
            name: "EmailConsent",
            table: "NotificationPreferences");

        migrationBuilder.DropColumn(
            name: "SmsConsent",
            table: "NotificationPreferences");

        migrationBuilder.DropColumn(
            name: "WebPushConsent",
            table: "NotificationPreferences");
    }
}
