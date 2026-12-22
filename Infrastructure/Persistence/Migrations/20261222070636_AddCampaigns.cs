using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222070636_AddCampaigns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "CampaignId",
            table: "OrderItems",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "CampaignClaims",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                VariantId = table.Column<Guid>(type: "uuid", nullable: false),
                OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Quantity = table.Column<int>(type: "integer", nullable: false),
                ClaimedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ReleasedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CampaignClaims", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Campaigns",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                StartAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                EndAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Priority = table.Column<int>(type: "integer", nullable: false),
                DiscountType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                DiscountValue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PerUserLimit = table.Column<int>(type: "integer", nullable: true),
                AllowDiscountCodes = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Campaigns", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CampaignQuotas",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                VariantId = table.Column<Guid>(type: "uuid", nullable: false),
                Quota = table.Column<int>(type: "integer", nullable: false),
                Claimed = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CampaignQuotas", x => x.Id);
                table.ForeignKey(
                    name: "FK_CampaignQuotas_Campaigns_CampaignId",
                    column: x => x.CampaignId,
                    principalTable: "Campaigns",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CampaignTargets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                TargetType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                TargetId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CampaignTargets", x => x.Id);
                table.ForeignKey(
                    name: "FK_CampaignTargets_Campaigns_CampaignId",
                    column: x => x.CampaignId,
                    principalTable: "Campaigns",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CampaignClaims_CampaignId_OrderId_VariantId",
            table: "CampaignClaims",
            columns: new[] { "CampaignId", "OrderId", "VariantId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CampaignClaims_CampaignId_UserId",
            table: "CampaignClaims",
            columns: new[] { "CampaignId", "UserId" });

        migrationBuilder.CreateIndex(
            name: "IX_CampaignQuotas_CampaignId_VariantId",
            table: "CampaignQuotas",
            columns: new[] { "CampaignId", "VariantId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Campaigns_Status_StartAt_EndAt",
            table: "Campaigns",
            columns: new[] { "Status", "StartAt", "EndAt" });

        migrationBuilder.CreateIndex(
            name: "IX_CampaignTargets_CampaignId_TargetType_TargetId",
            table: "CampaignTargets",
            columns: new[] { "CampaignId", "TargetType", "TargetId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CampaignClaims");

        migrationBuilder.DropTable(
            name: "CampaignQuotas");

        migrationBuilder.DropTable(
            name: "CampaignTargets");

        migrationBuilder.DropTable(
            name: "Campaigns");

        migrationBuilder.DropColumn(
            name: "CampaignId",
            table: "OrderItems");
    }
}
