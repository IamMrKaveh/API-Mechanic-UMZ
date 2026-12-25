using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225015622_AddMarketplaceVendors : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Vendors",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                LegalName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                TaxIdentifier = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                EconomicCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                PostalCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                PhoneNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ReviewNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                ReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DeletedBy = table.Column<Guid>(type: "uuid", nullable: true),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Vendors", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "VendorMembers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VendorId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                AddedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VendorMembers", x => x.Id);
                table.ForeignKey(
                    name: "FK_VendorMembers_Vendors_VendorId",
                    column: x => x.VendorId,
                    principalTable: "Vendors",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_VendorMembers_UserId",
            table: "VendorMembers",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_VendorMembers_VendorId_UserId",
            table: "VendorMembers",
            columns: new[] { "VendorId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Vendors_Name",
            table: "Vendors",
            column: "Name");

        migrationBuilder.CreateIndex(
            name: "IX_Vendors_Status",
            table: "Vendors",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_Vendors_TaxIdentifier",
            table: "Vendors",
            column: "TaxIdentifier",
            unique: true,
            filter: "\"IsDeleted\" = false");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "VendorMembers");

        migrationBuilder.DropTable(
            name: "Vendors");
    }
}
