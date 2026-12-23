using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223055729_AddTaxInvoices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "TaxCategoryId",
            table: "Products",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "TaxAmount",
            table: "OrderItems",
            type: "numeric(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "TaxCategoryName",
            table: "OrderItems",
            type: "character varying(120)",
            maxLength: 120,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TaxCurrency",
            table: "OrderItems",
            type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "IRT");

        migrationBuilder.AddColumn<decimal>(
            name: "TaxPercentage",
            table: "OrderItems",
            type: "numeric(18,4)",
            precision: 18,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.CreateTable(
            name: "Invoices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                SubmissionStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                SellerKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                FiscalYear = table.Column<int>(type: "integer", nullable: false),
                SequenceNumber = table.Column<long>(type: "bigint", nullable: false),
                InvoiceNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                OriginalInvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                CreditNoteReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                SellerLegalName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                SellerTaxIdentifier = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                SellerEconomicCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                SellerAddress = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                SellerPostalCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                SellerPhoneNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                BuyerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                BuyerFullName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                BuyerPhoneNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                BuyerAddress = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                BuyerPostalCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Currency = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                SubTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ShippingCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ShippingTaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                IssuedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                AuthorityReference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                SubmissionError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                SubmissionAttempts = table.Column<int>(type: "integer", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invoices", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "InvoiceSequences",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SellerKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                FiscalYear = table.Column<int>(type: "integer", nullable: false),
                LastNumber = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InvoiceSequences", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SellerIdentities",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SellerKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                LegalName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                TaxIdentifier = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                EconomicCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                PostalCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                PhoneNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SellerIdentities", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TaxCategories",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TaxCategories", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "InvoiceLines",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                InvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                OrderItemId = table.Column<Guid>(type: "uuid", nullable: true),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Sku = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Quantity = table.Column<int>(type: "integer", nullable: false),
                UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                GrossAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TaxableAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TaxPercentage = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                NetAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TaxCategoryName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InvoiceLines", x => x.Id);
                table.ForeignKey(
                    name: "FK_InvoiceLines_Invoices_InvoiceId",
                    column: x => x.InvoiceId,
                    principalTable: "Invoices",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TaxRates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TaxCategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                Percentage = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                EffectiveFrom = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                EffectiveTo = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TaxRates", x => x.Id);
                table.ForeignKey(
                    name: "FK_TaxRates_TaxCategories_TaxCategoryId",
                    column: x => x.TaxCategoryId,
                    principalTable: "TaxCategories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Products_TaxCategoryId",
            table: "Products",
            column: "TaxCategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_InvoiceLines_InvoiceId",
            table: "InvoiceLines",
            column: "InvoiceId");

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_BuyerUserId",
            table: "Invoices",
            column: "BuyerUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_InvoiceNumber",
            table: "Invoices",
            column: "InvoiceNumber",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_OrderId",
            table: "Invoices",
            column: "OrderId");

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_OriginalInvoiceId",
            table: "Invoices",
            column: "OriginalInvoiceId");

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_SellerKey_FiscalYear_SequenceNumber",
            table: "Invoices",
            columns: new[] { "SellerKey", "FiscalYear", "SequenceNumber" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_InvoiceSequences_SellerKey_FiscalYear",
            table: "InvoiceSequences",
            columns: new[] { "SellerKey", "FiscalYear" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SellerIdentities_SellerKey",
            table: "SellerIdentities",
            column: "SellerKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TaxCategories_IsDefault",
            table: "TaxCategories",
            column: "IsDefault");

        migrationBuilder.CreateIndex(
            name: "IX_TaxCategories_Name",
            table: "TaxCategories",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TaxRates_TaxCategoryId_EffectiveFrom",
            table: "TaxRates",
            columns: new[] { "TaxCategoryId", "EffectiveFrom" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "InvoiceLines");

        migrationBuilder.DropTable(
            name: "InvoiceSequences");

        migrationBuilder.DropTable(
            name: "SellerIdentities");

        migrationBuilder.DropTable(
            name: "TaxRates");

        migrationBuilder.DropTable(
            name: "Invoices");

        migrationBuilder.DropTable(
            name: "TaxCategories");

        migrationBuilder.DropIndex(
            name: "IX_Products_TaxCategoryId",
            table: "Products");

        migrationBuilder.DropColumn(
            name: "TaxCategoryId",
            table: "Products");

        migrationBuilder.DropColumn(
            name: "TaxAmount",
            table: "OrderItems");

        migrationBuilder.DropColumn(
            name: "TaxCategoryName",
            table: "OrderItems");

        migrationBuilder.DropColumn(
            name: "TaxCurrency",
            table: "OrderItems");

        migrationBuilder.DropColumn(
            name: "TaxPercentage",
            table: "OrderItems");
    }
}
