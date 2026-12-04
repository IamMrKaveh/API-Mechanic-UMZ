namespace SharedKernel.Exceptions;

/// <summary>
/// A definitive business rejection from a gateway. Retrying the same request
/// cannot make it valid, so reconciliation may mark the transaction as Failed.
/// </summary>
public class PermanentGatewayException : ExternalServiceException
{
    public PermanentGatewayException(string serviceName, string message)
        : base(serviceName, message)
    {
    }

    public PermanentGatewayException(string serviceName, string message, string? errorCode)
        : base(serviceName, message, errorCode)
    {
    }

    public PermanentGatewayException(string serviceName, string message, Exception innerException)
        : base(serviceName, message, innerException)
    {
    }

    public PermanentGatewayException(
        string serviceName,
        string message,
        string? errorCode,
        Exception innerException)
        : base(serviceName, message, errorCode, innerException)
    {
    }
}
