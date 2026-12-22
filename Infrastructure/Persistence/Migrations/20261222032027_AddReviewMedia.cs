using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222032027_AddReviewMedia : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ScanStatus",
            table: "Medias",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "Clean");

        migrationBuilder.CreateTable(
            name: "ReviewMedias",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ReviewId = table.Column<Guid>(type: "uuid", nullable: false),
                MediaId = table.Column<Guid>(type: "uuid", nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReviewMedias", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReviewMedias_Medias_MediaId",
                    column: x => x.MediaId,
                    principalTable: "Medias",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReviewMedias_ProductReviews_ReviewId",
                    column: x => x.ReviewId,
                    principalTable: "ProductReviews",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ReviewMedias_MediaId",
            table: "ReviewMedias",
            column: "MediaId");

        migrationBuilder.CreateIndex(
            name: "IX_ReviewMedias_ReviewId_MediaId",
            table: "ReviewMedias",
            columns: new[] { "ReviewId", "MediaId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ReviewMedias");

        migrationBuilder.DropColumn(
            name: "ScanStatus",
            table: "Medias");
    }
}
