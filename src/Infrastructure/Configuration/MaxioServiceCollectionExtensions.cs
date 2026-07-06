using System;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;
using Microsoft.eShopWeb.Infrastructure.Services.Maxio;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Microsoft.eShopWeb.Infrastructure.Configuration;

/// <summary>
/// Shared composition-root wiring for the Maxio integration, used by both hosts (Web and
/// PublicApi). Keeping this in Infrastructure means the outbound base-URL resolution and the
/// provider credentials live in exactly one place (§2.2/§4.3).
/// </summary>
public static class MaxioServiceCollectionExtensions
{
    public static IServiceCollection AddMaxioBillingClient(this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<MaxioSettings>(configuration.GetSection("Maxio"));

        // Typed client via IHttpClientFactory. BaseAddress is resolved from configuration so the
        // SAME build can target prod / dev / a local mock — explicit Maxio:BaseUrl wins, else
        // derive from Subdomain (§2.3). The host is never hardcoded.
        services.AddHttpClient<IBillingClient, MaxioBillingClient>((sp, http) =>
        {
            var settings = sp.GetRequiredService<IOptions<MaxioSettings>>().Value;

            // Trailing slash so relative request paths combine against the authority.
            http.BaseAddress = new Uri(settings.ResolveBaseUrl().TrimEnd('/') + "/");

            // Maxio uses HTTP Basic auth: username = API key, password = "x".
            var credentials = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{settings.ApiKey}:x"));
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials);
            http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        });

        return services;
    }
}
