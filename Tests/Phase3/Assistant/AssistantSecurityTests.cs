using Application.Assistant.Services;

namespace Tests.Phase3.Assistant;

public class AssistantSecurityTests
{
    [Fact]
    public void Mask_ReplacesMobileAndLandlinePhoneNumbers()
    {
        var text = "شماره من 09123456789 و تلفن ثابت 02188776655 است.";

        var masked = AssistantDataMasker.Mask(text);

        masked.ShouldNotContain("09123456789");
        masked.ShouldNotContain("02188776655");
        masked.ShouldContain(AssistantDataMasker.PhonePlaceholder);
    }

    [Fact]
    public void Mask_ReplacesAddressLabelAndAddressClauses()
    {
        var text = "آدرس: تهران، خیابان ولیعصر، پلاک ۱۲\nلطفا سریع ارسال کنید.";

        var masked = AssistantDataMasker.Mask(text);

        masked.ShouldNotContain("تهران");
        masked.ShouldContain(AssistantDataMasker.AddressPlaceholder);
        masked.ShouldContain("لطفا سریع ارسال کنید.");
    }

    [Fact]
    public void Mask_LeavesNormalTextUntouched()
    {
        AssistantDataMasker.Mask("سلام، وضعیت سفارش من چیست؟")
            .ShouldBe("سلام، وضعیت سفارش من چیست؟");
        AssistantDataMasker.Mask(null).ShouldBe(string.Empty);
    }

    [Fact]
    public void ToUntrustedContext_StripsHtmlEscapesTagsAndMasksData()
    {
        var context = AssistantDataMasker.ToUntrustedContext(
            "<b>تماس</b> با 09123456789 <script>alert(1)</script>");

        context.ShouldNotContain("<");
        context.ShouldNotContain(">");
        context.ShouldNotContain("09123456789");
        context.ShouldContain(AssistantDataMasker.PhonePlaceholder);
    }

    [Theory]
    [InlineData("سفارش‌های من را نشان بده", AssistantIntentKind.MyOrders)]
    [InlineData("سفارشات من", AssistantIntentKind.MyOrders)]
    [InlineData("my orders", AssistantIntentKind.MyOrders)]
    [InlineData("وضعیت سفارش ORD-20261225-ABCD1234", AssistantIntentKind.OrderStatus)]
    [InlineData("order status", AssistantIntentKind.OrderStatus)]
    [InlineData("قیمت محصولات را بگو", AssistantIntentKind.ProductSearch)]
    [InlineData("search product", AssistantIntentKind.ProductSearch)]
    [InlineData("سیاست بازگشت کالا چیست؟", AssistantIntentKind.None)]
    public void IntentResolver_ClassifiesMessagesDeterministically(string message, AssistantIntentKind expected)
    {
        AssistantIntentResolver.Resolve(message).Kind.ShouldBe(expected);
    }

    [Fact]
    public void IntentResolver_ExtractsTheOrderIdentifier()
    {
        var intent = AssistantIntentResolver.Resolve("وضعیت سفارش ORD-20261225-ABCD1234 را بگو");

        intent.Kind.ShouldBe(AssistantIntentKind.OrderStatus);
        intent.OrderIdentifier.ShouldBe("ORD-20261225-ABCD1234");
    }

    [Theory]
    [InlineData("پرداخت من ناموفق بود", "Billing")]
    [InlineData("ورود به حساب خطا می‌دهد", "Technical")]
    [InlineData("سفارش من ارسال نشده", "Order")]
    [InlineData("سلام وقت بخیر", "General")]
    public void Classifier_SuggestsCategory(string text, string expected)
    {
        AssistantTicketClassifier.SuggestCategory(text).ShouldBe(expected);
    }

    [Theory]
    [InlineData("این مشکل فوری است", "Urgent")]
    [InlineData("شکایت از تاخیر ارسال", "High")]
    [InlineData("سلام", "Normal")]
    public void Classifier_SuggestsPriority(string text, string expected)
    {
        AssistantTicketClassifier.SuggestPriority(text).ShouldBe(expected);
    }
}
