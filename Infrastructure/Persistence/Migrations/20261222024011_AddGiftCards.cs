using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222024011_AddGiftCards : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsGiftCard",
            table: "Products",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "GiftCards",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CodeHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                IssuedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                RedeemedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                RedeemedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GiftCards", x => x.Id);
                table.ForeignKey(
                    name: "FK_GiftCards_Orders_OrderId",
                    column: x => x.OrderId,
                    principalTable: "Orders",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_GiftCards_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_GiftCards_Users_RedeemedByUserId",
                    column: x => x.RedeemedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "IX_GiftCards_CodeHash",
            table: "GiftCards",
            column: "CodeHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_GiftCards_OrderId_ProductId",
            table: "GiftCards",
            columns: new[] { "OrderId", "ProductId" });

        migrationBuilder.CreateIndex(
            name: "IX_GiftCards_ProductId",
            table: "GiftCards",
            column: "ProductId");

        migrationBuilder.CreateIndex(
            name: "IX_GiftCards_RedeemedByUserId",
            table: "GiftCards",
            column: "RedeemedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_GiftCards_Status_ExpiresAt",
            table: "GiftCards",
            columns: new[] { "Status", "ExpiresAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "GiftCards");

        migrationBuilder.DropColumn(
            name: "IsGiftCard",
            table: "Products");
    }
}
