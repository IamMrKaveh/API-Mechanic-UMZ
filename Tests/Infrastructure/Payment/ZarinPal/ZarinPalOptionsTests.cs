using System.ComponentModel.DataAnnotations;
using Infrastructure.Payment.ZarinPal.Options;

namespace Tests.Infrastructure.Payment.ZarinPal;

public class ZarinPalOptionsTests
{
    [Fact]
    public void Defaults_RequireExplicitUseSandboxAndMerchantId()
    {
        var options = new ZarinPalOptions();
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();

        var isValid = Validator.TryValidateObject(
            options,
            new ValidationContext(options),
            results,
            validateAllProperties: true);

        isValid.ShouldBeFalse();
        results.ShouldContain(result => result.MemberNames.Contains(nameof(ZarinPalOptions.UseSandbox)));
        results.ShouldContain(result => result.MemberNames.Contains(nameof(ZarinPalOptions.MerchantId)));
    }

    [Fact]
    public void ExplicitLiveConfiguration_PassesDataAnnotations()
    {
        var options = new ZarinPalOptions
        {
            UseSandbox = false,
            MerchantId = "11111111-1111-1111-1111-111111111111"
        };
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();

        var isValid = Validator.TryValidateObject(
            options,
            new ValidationContext(options),
            results,
            validateAllProperties: true);

        isValid.ShouldBeTrue();
        results.ShouldBeEmpty();
    }
}
