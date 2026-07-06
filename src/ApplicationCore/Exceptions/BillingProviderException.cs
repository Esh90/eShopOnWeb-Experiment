using System;

namespace Microsoft.eShopWeb.ApplicationCore.Exceptions;

/// <summary>
/// Raised when the billing provider rejects a request or returns an unexpected response.
/// Mirrors the repo's existing domain exceptions (e.g. <see cref="DuplicateException"/>,
/// <c>BasketNotFoundException</c>). Carries the provider's HTTP status where available so
/// callers can surface a friendly message.
/// </summary>
public class BillingProviderException : Exception
{
    public BillingProviderException(string message) : base(message)
    {
    }

    public BillingProviderException(string message, Exception innerException) : base(message, innerException)
    {
    }

    public BillingProviderException(string message, int? statusCode, string? responseBody = null) : base(message)
    {
        StatusCode = statusCode;
        ResponseBody = responseBody;
    }

    /// <summary>The provider's HTTP status code, when the failure originated from an HTTP response.</summary>
    public int? StatusCode { get; }

    /// <summary>The provider's raw response body, when available.</summary>
    public string? ResponseBody { get; }
}
