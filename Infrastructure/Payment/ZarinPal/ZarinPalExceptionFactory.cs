using System.Globalization;
using SharedKernel.Exceptions;

namespace Infrastructure.Payment.ZarinPal;

internal static class ZarinPalExceptionFactory
{
    private static readonly HashSet<int> PermanentCodes =
    [
        -9, -10, -11, -13, -14, -15, -16, -17, -18, -19,
        -22, -40, -41, -50, -51, -53, -54, -55, -1
    ];

    public static TransientGatewayException Communication(
        string gatewayName,
        string message,
        Exception innerException)
        => new(gatewayName, message, innerException);

    public static ExternalServiceException Business(
        string gatewayName,
        int code,
        string message)
    {
        var errorCode = code.ToString(CultureInfo.InvariantCulture);
        return code switch
        {
            -12 or -52 => new TransientGatewayException(gatewayName, message, errorCode),
            _ when PermanentCodes.Contains(code) =>
                new PermanentGatewayException(gatewayName, message, errorCode),
            _ => new ExternalServiceException(gatewayName, message, errorCode)
        };
    }
}
