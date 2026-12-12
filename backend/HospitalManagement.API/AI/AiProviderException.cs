namespace HospitalManagement.API.AI;

public sealed class AiProviderException : Exception
{
    public AiProviderException(string provider, int? statusCode = null, Exception? innerException = null)
        : base($"{provider} request failed.", innerException)
    {
        Provider = provider;
        StatusCode = statusCode;
    }

    public string Provider { get; }
    public int? StatusCode { get; }
}

public sealed class AiConfigurationException(string message) : Exception(message)
{
}
