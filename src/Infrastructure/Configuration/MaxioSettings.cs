using System;

namespace Microsoft.eShopWeb.Infrastructure.Configuration;

/// <summary>
/// Typed options for the Maxio Advanced Billing integration (mirrors the repo's
/// <c>CatalogSettings</c> usage). Bound from the <c>Maxio</c> configuration section; the API key
/// arrives via .NET user-secrets and is never committed.
///
/// The <b>outbound target server is configuration-driven</b> (§2.3): <see cref="ResolveBaseUrl"/>
/// honors an explicit <see cref="BaseUrl"/> verbatim when present, and only otherwise derives the
/// host from <see cref="Subdomain"/>. This lets the same build target production, a dev/sandbox
/// tenant, or a local mock server with no code change.
/// </summary>
public class MaxioSettings
{
    /// <summary>Maxio Chargify API key (Basic-auth username). Secret — user-secrets only.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>The Advanced Billing site subdomain, e.g. <c>apimatic-hackathon</c>.</summary>
    public string Subdomain { get; set; } = string.Empty;

    /// <summary>
    /// Maxio data-center region (US/EU). This is a separate axis from the deployment target,
    /// which is controlled by <see cref="BaseUrl"/>. The OpenAPI specification documents only the
    /// <c>{subdomain}.chargify.com</c> host, so EU-region sites must set <see cref="BaseUrl"/>
    /// explicitly rather than have a host silently guessed here.
    /// </summary>
    public string Environment { get; set; } = "US";

    /// <summary>
    /// Optional explicit outbound base URL. When set it WINS over the subdomain-derived host,
    /// so the same build can be pointed at prod, a dev/sandbox tenant, or a local mock server
    /// (e.g. <c>http://localhost:8080</c>) purely through configuration.
    /// </summary>
    public string? BaseUrl { get; set; }

    public string ProductFamilyHandle { get; set; } = string.Empty;
    public int ProductFamilyId { get; set; }

    public string DefaultProductHandle { get; set; } = string.Empty;
    public int DefaultProductId { get; set; }

    public string AlternateProductHandle { get; set; } = string.Empty;
    public int AlternateProductId { get; set; }

    public string MeteredComponentHandle { get; set; } = string.Empty;
    public int MeteredComponentId { get; set; }

    /// <summary>
    /// Resolves the outbound base URL: the explicit <see cref="BaseUrl"/> when present,
    /// otherwise the host derived from <see cref="Subdomain"/> per the OpenAPI server template
    /// (<c>https://{subdomain}.chargify.com</c>). This is the single place retargeting happens.
    /// </summary>
    public string ResolveBaseUrl()
    {
        if (!string.IsNullOrWhiteSpace(BaseUrl))
        {
            return BaseUrl.Trim();
        }

        if (string.IsNullOrWhiteSpace(Subdomain))
        {
            throw new InvalidOperationException(
                "Maxio configuration is missing: set either 'Maxio:BaseUrl' or 'Maxio:Subdomain'.");
        }

        return $"https://{Subdomain.Trim()}.chargify.com";
    }
}
