using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222023411_AddReferralProgram : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ReferralCode",
            table: "Users",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ReferralRelations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ReferrerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                RefereeUserId = table.Column<Guid>(type: "uuid", nullable: false),
                ReferralCode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                QualifiedOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                RewardAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                RefereeRewardAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                HoldReason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                RewardedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReferralRelations", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReferralRelations_Users_RefereeUserId",
                    column: x => x.RefereeUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ReferralRelations_Users_ReferrerUserId",
                    column: x => x.ReferrerUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Users_ReferralCode",
            table: "Users",
            column: "ReferralCode",
            unique: true,
            filter: "\"ReferralCode\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ReferralRelations_QualifiedOrderId",
            table: "ReferralRelations",
            column: "QualifiedOrderId",
            unique: true,
            filter: "\"QualifiedOrderId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ReferralRelations_RefereeUserId",
            table: "ReferralRelations",
            column: "RefereeUserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReferralRelations_ReferrerUserId_CreatedAt",
            table: "ReferralRelations",
            columns: new[] { "ReferrerUserId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ReferralRelations_ReferrerUserId_Status_RewardedAt",
            table: "ReferralRelations",
            columns: new[] { "ReferrerUserId", "Status", "RewardedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ReferralRelations");

        migrationBuilder.DropIndex(
            name: "IX_Users_ReferralCode",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "ReferralCode",
            table: "Users");
    }
}
