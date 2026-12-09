using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261209031322_DropCartShadowUserId1 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Carts_Users_UserId1",
            table: "Carts");

        migrationBuilder.DropIndex(
            name: "IX_Carts_UserId1",
            table: "Carts");

        migrationBuilder.DropColumn(
            name: "UserId1",
            table: "Carts");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "UserId1",
            table: "Carts",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Carts_UserId1",
            table: "Carts",
            column: "UserId1");

        migrationBuilder.AddForeignKey(
            name: "FK_Carts_Users_UserId1",
            table: "Carts",
            column: "UserId1",
            principalTable: "Users",
            principalColumn: "Id");
    }
}
