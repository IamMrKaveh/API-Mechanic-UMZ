namespace SharedKernel.Exceptions;

/// <summary>
/// A gateway failure that may succeed when retried, such as a network error,
/// timeout, rate limit, or an unexpected upstream failure.
/// </summary>
public class TransientGatewayException : ExternalServiceException
{
    public TransientGatewayException(string serviceName, string message)
        : base(serviceName, message)
    {
    }

    public TransientGatewayException(string serviceName, string message, string? errorCode)
        : base(serviceName, message, errorCode)
    {
    }

    public TransientGatewayException(string serviceName, string message, Exception innerException)
        : base(serviceName, message, innerException)
    {
    }

    public TransientGatewayException(
        string serviceName,
        string message,
        string? errorCode,
        Exception innerException)
        : base(serviceName, message, errorCode, innerException)
    {
    }
}
