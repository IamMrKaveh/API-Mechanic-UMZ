using Application.Tax.Features.Commands.AssignProductTaxCategory;
using Application.Tax.Features.Commands.CreateTaxCategory;
using Application.Tax.Features.Commands.CreateTaxRate;
using Application.Tax.Features.Commands.IssueCreditNote;
using Application.Tax.Features.Commands.IssueInvoice;
using Application.Tax.Features.Commands.SubmitInvoice;
using Application.Tax.Features.Commands.UpsertSellerIdentity;
using FluentValidation.TestHelper;

namespace Tests.Application.Tax;

public class TaxValidatorTests
{
    [Fact]
    public void CreateTaxCategory_RequiresAName()
    {
        new CreateTaxCategoryValidator()
            .TestValidate(new CreateTaxCategoryCommand(string.Empty, null, false))
            .ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void CreateTaxCategory_RejectsAnOverlongName()
    {
        new CreateTaxCategoryValidator()
            .TestValidate(new CreateTaxCategoryCommand(new string('a', 121), null, false))
            .ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void CreateTaxRate_RejectsAPercentageOutsideZeroToHundred()
    {
        var validator = new CreateTaxRateValidator();
        var now = new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);

        validator.TestValidate(new CreateTaxRateCommand(Guid.NewGuid(), -1m, now, null))
            .ShouldHaveValidationErrorFor(x => x.Percentage);

        validator.TestValidate(new CreateTaxRateCommand(Guid.NewGuid(), 101m, now, null))
            .ShouldHaveValidationErrorFor(x => x.Percentage);

        validator.TestValidate(new CreateTaxRateCommand(Guid.NewGuid(), 9m, now, null))
            .ShouldNotHaveValidationErrorFor(x => x.Percentage);
    }

    [Fact]
    public void CreateTaxRate_RejectsAnEndBeforeTheStart()
    {
        var from = new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);

        new CreateTaxRateValidator()
            .TestValidate(new CreateTaxRateCommand(Guid.NewGuid(), 9m, from, from.AddDays(-1)))
            .ShouldHaveValidationErrorFor(x => x.EffectiveTo);
    }

    [Fact]
    public void IssueInvoice_RequiresAnOrderId()
    {
        new IssueInvoiceValidator()
            .TestValidate(new IssueInvoiceCommand(Guid.Empty))
            .ShouldHaveValidationErrorFor(x => x.OrderId);
    }

    [Fact]
    public void IssueCreditNote_RequiresAReason()
    {
        new IssueCreditNoteValidator()
            .TestValidate(new IssueCreditNoteCommand(Guid.NewGuid(), string.Empty))
            .ShouldHaveValidationErrorFor(x => x.Reason);
    }

    [Fact]
    public void SubmitInvoice_RequiresAnInvoiceId()
    {
        new SubmitInvoiceValidator()
            .TestValidate(new SubmitInvoiceCommand(Guid.Empty))
            .ShouldHaveValidationErrorFor(x => x.InvoiceId);
    }

    [Fact]
    public void AssignProductTaxCategory_RequiresAProductId()
    {
        new AssignProductTaxCategoryValidator()
            .TestValidate(new AssignProductTaxCategoryCommand(Guid.Empty, null))
            .ShouldHaveValidationErrorFor(x => x.ProductId);
    }

    [Fact]
    public void AssignProductTaxCategory_AllowsClearingTheCategory()
    {
        new AssignProductTaxCategoryValidator()
            .TestValidate(new AssignProductTaxCategoryCommand(Guid.NewGuid(), null))
            .ShouldNotHaveValidationErrorFor(x => x.TaxCategoryId);
    }

    [Fact]
    public void UpsertSellerIdentity_RequiresTheLegalIdentity()
    {
        var result = new UpsertSellerIdentityValidator().TestValidate(
            new UpsertSellerIdentityCommand(
                string.Empty,
                string.Empty,
                string.Empty,
                null,
                string.Empty,
                string.Empty,
                string.Empty,
                "not-an-email"));

        result.ShouldHaveValidationErrorFor(x => x.SellerKey);
        result.ShouldHaveValidationErrorFor(x => x.LegalName);
        result.ShouldHaveValidationErrorFor(x => x.TaxIdentifier);
        result.ShouldHaveValidationErrorFor(x => x.Address);
        result.ShouldHaveValidationErrorFor(x => x.PostalCode);
        result.ShouldHaveValidationErrorFor(x => x.PhoneNumber);
        result.ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public void UpsertSellerIdentity_AcceptsACompleteIdentity()
    {
        new UpsertSellerIdentityValidator().TestValidate(
            new UpsertSellerIdentityCommand(
                "platform",
                "شرکت تست",
                "10103948211",
                "411598741263",
                "تهران، خیابان تست",
                "1234567890",
                "02188776655",
                "tax@example.com"))
            .ShouldNotHaveAnyValidationErrors();
    }
}
