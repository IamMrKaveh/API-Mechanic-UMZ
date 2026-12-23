namespace Application.Tax.Features.Commands.CreateTaxCategory;

public class CreateTaxCategoryValidator : AbstractValidator<CreateTaxCategoryCommand>
{
    public CreateTaxCategoryValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithName("نام دسته‌بندی مالیاتی").WithMessage("نام دسته‌بندی مالیاتی الزامی است.")
            .MaximumLength(120).WithName("نام دسته‌بندی مالیاتی")
            .WithMessage("نام دسته‌بندی مالیاتی نمی‌تواند بیش از ۱۲۰ کاراکتر باشد.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithName("توضیح").WithMessage("توضیح نمی‌تواند بیش از ۵۰۰ کاراکتر باشد.");
    }
}
