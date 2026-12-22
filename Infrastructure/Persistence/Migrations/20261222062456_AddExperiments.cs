using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222062456_AddExperiments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ExperimentAssignments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ExperimentId = table.Column<Guid>(type: "uuid", nullable: false),
                SubjectKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                VariantKey = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                GuestToken = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                AssignedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExperimentAssignments", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ExperimentConversions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ExperimentId = table.Column<Guid>(type: "uuid", nullable: false),
                SubjectKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                VariantKey = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                Revenue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ConvertedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExperimentConversions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ExperimentExposures",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ExperimentId = table.Column<Guid>(type: "uuid", nullable: false),
                SubjectKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                VariantKey = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ExposedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExperimentExposures", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Experiments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                TrafficAllocation = table.Column<int>(type: "integer", nullable: false),
                PrimaryMetric = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                StartAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                EndAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Experiments", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ExperimentVariants",
            columns: table => new
            {
                Key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ExperimentId = table.Column<Guid>(type: "uuid", nullable: false),
                Weight = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExperimentVariants", x => new { x.ExperimentId, x.Key });
                table.ForeignKey(
                    name: "FK_ExperimentVariants_Experiments_ExperimentId",
                    column: x => x.ExperimentId,
                    principalTable: "Experiments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ExperimentAssignments_ExperimentId_SubjectKey",
            table: "ExperimentAssignments",
            columns: new[] { "ExperimentId", "SubjectKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ExperimentAssignments_GuestToken",
            table: "ExperimentAssignments",
            column: "GuestToken");

        migrationBuilder.CreateIndex(
            name: "IX_ExperimentAssignments_UserId",
            table: "ExperimentAssignments",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_ExperimentConversions_ExperimentId_OrderId",
            table: "ExperimentConversions",
            columns: new[] { "ExperimentId", "OrderId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ExperimentConversions_ExperimentId_VariantKey",
            table: "ExperimentConversions",
            columns: new[] { "ExperimentId", "VariantKey" });

        migrationBuilder.CreateIndex(
            name: "IX_ExperimentExposures_ExperimentId_SubjectKey",
            table: "ExperimentExposures",
            columns: new[] { "ExperimentId", "SubjectKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ExperimentExposures_ExperimentId_VariantKey",
            table: "ExperimentExposures",
            columns: new[] { "ExperimentId", "VariantKey" });

        migrationBuilder.CreateIndex(
            name: "IX_Experiments_Key",
            table: "Experiments",
            column: "Key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Experiments_Status_StartAt_EndAt",
            table: "Experiments",
            columns: new[] { "Status", "StartAt", "EndAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ExperimentAssignments");

        migrationBuilder.DropTable(
            name: "ExperimentConversions");

        migrationBuilder.DropTable(
            name: "ExperimentExposures");

        migrationBuilder.DropTable(
            name: "ExperimentVariants");

        migrationBuilder.DropTable(
            name: "Experiments");
    }
}
