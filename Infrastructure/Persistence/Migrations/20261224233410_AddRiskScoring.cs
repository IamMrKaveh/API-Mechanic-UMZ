using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224233410_AddRiskScoring : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "IpHash",
            table: "Orders",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "UserAgentHash",
            table: "Orders",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "OrderRiskAssessments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Score = table.Column<int>(type: "integer", nullable: false),
                RuleScore = table.Column<int>(type: "integer", nullable: false),
                ModelScore = table.Column<int>(type: "integer", nullable: true),
                ModelVersion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ShadowModelVersion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                FeatureVector = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                AttemptCount = table.Column<int>(type: "integer", nullable: false),
                LastError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                ReviewReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                ReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrderRiskAssessments", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RiskModels",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VersionNumber = table.Column<int>(type: "integer", nullable: false),
                Intercept = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                Precision = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                Recall = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                SampleCount = table.Column<int>(type: "integer", nullable: false),
                FraudSampleCount = table.Column<int>(type: "integer", nullable: false),
                IsOperative = table.Column<bool>(type: "boolean", nullable: false),
                TrainedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                PromotedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RiskModels", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RiskSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                HoldThreshold = table.Column<int>(type: "integer", nullable: false),
                MinimumLabelledOutcomes = table.Column<int>(type: "integer", nullable: false),
                RetentionDays = table.Column<int>(type: "integer", nullable: false),
                ModelOperative = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RiskSettings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OrderRiskFactors",
            columns: table => new
            {
                Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                OrderRiskAssessmentId = table.Column<Guid>(type: "uuid", nullable: false),
                Label = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Points = table.Column<int>(type: "integer", nullable: false),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrderRiskFactors", x => new { x.OrderRiskAssessmentId, x.Code });
                table.ForeignKey(
                    name: "FK_OrderRiskFactors_OrderRiskAssessments_OrderRiskAssessmentId",
                    column: x => x.OrderRiskAssessmentId,
                    principalTable: "OrderRiskAssessments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RiskModelCoefficients",
            columns: table => new
            {
                Feature = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                RiskModelId = table.Column<Guid>(type: "uuid", nullable: false),
                Weight = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RiskModelCoefficients", x => new { x.RiskModelId, x.Feature });
                table.ForeignKey(
                    name: "FK_RiskModelCoefficients_RiskModels_RiskModelId",
                    column: x => x.RiskModelId,
                    principalTable: "RiskModels",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OrderRiskAssessments_CreatedAt",
            table: "OrderRiskAssessments",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_OrderRiskAssessments_OrderId",
            table: "OrderRiskAssessments",
            column: "OrderId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OrderRiskAssessments_Status",
            table: "OrderRiskAssessments",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_OrderRiskAssessments_Status_CreatedAt",
            table: "OrderRiskAssessments",
            columns: new[] { "Status", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_RiskModels_IsOperative",
            table: "RiskModels",
            column: "IsOperative");

        migrationBuilder.CreateIndex(
            name: "IX_RiskModels_VersionNumber",
            table: "RiskModels",
            column: "VersionNumber",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "OrderRiskFactors");

        migrationBuilder.DropTable(
            name: "RiskModelCoefficients");

        migrationBuilder.DropTable(
            name: "RiskSettings");

        migrationBuilder.DropTable(
            name: "OrderRiskAssessments");

        migrationBuilder.DropTable(
            name: "RiskModels");

        migrationBuilder.DropColumn(
            name: "IpHash",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "UserAgentHash",
            table: "Orders");
    }
}
