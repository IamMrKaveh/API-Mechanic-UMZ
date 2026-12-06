namespace Application.Order.Features.Shared;

public static class CheckoutPaymentFailureMetadata
{
    public const string CompensationRequired = "checkout.payment.compensation_required";
    public const string Authority = "checkout.payment.authority";
    public const string PaymentUrl = "checkout.payment.payment_url";
    public const string TransactionId = "checkout.payment.transaction_id";
}
