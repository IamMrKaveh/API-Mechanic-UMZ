using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223071643_AddLoyalty : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "LoyaltyEntries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Reason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Reference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Bucket = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Points = table.Column<int>(type: "integer", nullable: false),
                OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LoyaltyEntries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "LoyaltyTiers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                MinSpend = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                EarnMultiplier = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                FreeShipping = table.Column<bool>(type: "boolean", nullable: false),
                EarlyCampaignAccessHours = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LoyaltyTiers", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_LoyaltyEntries_OrderId",
            table: "LoyaltyEntries",
            column: "OrderId");

        migrationBuilder.CreateIndex(
            name: "IX_LoyaltyEntries_Reason_Reference",
            table: "LoyaltyEntries",
            columns: new[] { "Reason", "Reference" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LoyaltyEntries_UserId",
            table: "LoyaltyEntries",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_LoyaltyEntries_UserId_Bucket_ExpiresAt",
            table: "LoyaltyEntries",
            columns: new[] { "UserId", "Bucket", "ExpiresAt" });

        migrationBuilder.CreateIndex(
            name: "IX_LoyaltyTiers_MinSpend",
            table: "LoyaltyTiers",
            column: "MinSpend");

        migrationBuilder.CreateIndex(
            name: "IX_LoyaltyTiers_Name",
            table: "LoyaltyTiers",
            column: "Name",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "LoyaltyEntries");

        migrationBuilder.DropTable(
            name: "LoyaltyTiers");
    }
}
