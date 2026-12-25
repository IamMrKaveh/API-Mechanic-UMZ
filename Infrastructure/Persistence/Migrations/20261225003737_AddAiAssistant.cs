using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225003737_AddAiAssistant : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Conversations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                TicketId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                LastMessageAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Conversations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "KnowledgeArticles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Content = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: false),
                IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_KnowledgeArticles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ConversationMessages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Content = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                SourcesJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                TokenCount = table.Column<int>(type: "integer", nullable: false),
                Degraded = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ConversationMessages", x => x.Id);
                table.ForeignKey(
                    name: "FK_ConversationMessages_Conversations_ConversationId",
                    column: x => x.ConversationId,
                    principalTable: "Conversations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ConversationMessages_ConversationId",
            table: "ConversationMessages",
            column: "ConversationId");

        migrationBuilder.CreateIndex(
            name: "IX_ConversationMessages_CreatedAt",
            table: "ConversationMessages",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_LastMessageAt",
            table: "Conversations",
            column: "LastMessageAt");

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_TicketId",
            table: "Conversations",
            column: "TicketId");

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_UserId",
            table: "Conversations",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeArticles_IsPublished",
            table: "KnowledgeArticles",
            column: "IsPublished");

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeArticles_UpdatedAt",
            table: "KnowledgeArticles",
            column: "UpdatedAt");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ConversationMessages");

        migrationBuilder.DropTable(
            name: "KnowledgeArticles");

        migrationBuilder.DropTable(
            name: "Conversations");
    }
}
