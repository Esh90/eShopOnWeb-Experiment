using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;
using Microsoft.eShopWeb.ApplicationCore.Exceptions;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;
using Microsoft.eShopWeb.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace Microsoft.eShopWeb.Infrastructure.Services.Maxio;

/// <summary>
/// The single integration point with the Maxio Advanced Billing provider. Implements the
/// provider-agnostic <see cref="IBillingClient"/> over a typed <see cref="HttpClient"/>
/// (composed via <c>IHttpClientFactory</c>), mirroring how <c>EmailSender</c>/<c>EfRepository</c>
/// live in Infrastructure. Nothing else in the app talks to the provider.
///
/// The outbound base URL and Basic-auth credentials are applied to the <see cref="HttpClient"/>
/// in the composition root from <see cref="MaxioSettings"/> (explicit BaseUrl wins — §2.3/§4.3),
/// so retargeting prod/dev/mock never leaks past configuration.
/// </summary>
public class MaxioBillingClient : IBillingClient
{
    private readonly HttpClient _httpClient;
    private readonly MaxioSettings _settings;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public MaxioBillingClient(HttpClient httpClient, IOptions<MaxioSettings> settings)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
    }

    public async Task<IReadOnlyCollection<SubscriptionPlan>> ListPlansAsync(CancellationToken cancellationToken = default)
    {
        var products = await GetAsync<List<ProductWrapper>>(
            $"product_families/{_settings.ProductFamilyId}/products.json", cancellationToken);

        return products
            .Where(p => p.Product is not null)
            .Select(p => MapPlan(p.Product!))
            .ToList();
    }

    public async Task<int?> FindCustomerIdByReferenceAsync(string reference, CancellationToken cancellationToken = default)
    {
        var customer = await GetOrNullAsync<CustomerWrapper>(
            $"customers/lookup.json?reference={Uri.EscapeDataString(reference)}", cancellationToken);
        return customer?.Customer?.Id;
    }

    public async Task<int> CreateCustomerAsync(string reference, string email, string firstName, string lastName, CancellationToken cancellationToken = default)
    {
        var request = new CreateCustomerRequest
        {
            Customer = new CreateCustomerBody
            {
                FirstName = firstName,
                LastName = lastName,
                Email = email,
                Reference = reference
            }
        };

        var response = await SendAsync<CustomerWrapper>(HttpMethod.Post, "customers.json", request, cancellationToken);
        return response.Customer?.Id
            ?? throw new BillingProviderException("Provider did not return a customer id after creation.");
    }

    public async Task<Subscription> CreateSubscriptionAsync(int customerId, string productHandle, CancellationToken cancellationToken = default)
    {
        var request = new CreateSubscriptionRequest
        {
            Subscription = new CreateSubscriptionBody { CustomerId = customerId, ProductHandle = productHandle }
        };

        var response = await SendAsync<SubscriptionWrapper>(HttpMethod.Post, "subscriptions.json", request, cancellationToken);
        return MapSubscription(response);
    }

    public async Task<IReadOnlyCollection<Subscription>> ListCustomerSubscriptionsAsync(int customerId, CancellationToken cancellationToken = default)
    {
        var subscriptions = await GetAsync<List<SubscriptionWrapper>>(
            $"customers/{customerId}/subscriptions.json", cancellationToken);

        return subscriptions
            .Where(s => s.Subscription is not null)
            .Select(MapSubscription)
            .ToList();
    }

    public async Task<Subscription?> GetSubscriptionAsync(int subscriptionId, CancellationToken cancellationToken = default)
    {
        var response = await GetOrNullAsync<SubscriptionWrapper>($"subscriptions/{subscriptionId}.json", cancellationToken);
        return response is null ? null : MapSubscription(response);
    }

    public async Task<BillingComponent> GetMeteredComponentAsync(CancellationToken cancellationToken = default)
    {
        var response = await GetAsync<ComponentWrapper>($"components/{_settings.MeteredComponentId}.json", cancellationToken);
        var c = response.Component
            ?? throw new BillingProviderException("Provider returned an empty component payload.");

        return new BillingComponent(
            c.Id,
            c.Handle ?? string.Empty,
            c.Name ?? string.Empty,
            c.Kind ?? string.Empty,
            c.PricingScheme,
            ParseDecimal(c.UnitPrice));
    }

    public async Task<int> RecordUsageAsync(int subscriptionId, int quantity, string? memo, CancellationToken cancellationToken = default)
    {
        var request = new CreateUsageRequest { Usage = new CreateUsageBody { Quantity = quantity, Memo = memo } };

        var response = await SendAsync<UsageResponseWrapper>(
            HttpMethod.Post,
            $"subscriptions/{subscriptionId}/components/{_settings.MeteredComponentId}/usages.json",
            request,
            cancellationToken);

        return (int)(response.Usage?.Id ?? 0);
    }

    public async Task<int?> GetUsageBalanceAsync(int subscriptionId, CancellationToken cancellationToken = default)
    {
        var response = await GetAsync<SubscriptionComponentWrapper>(
            $"subscriptions/{subscriptionId}/components/{_settings.MeteredComponentId}.json", cancellationToken);
        return response.Component?.UnitBalance;
    }

    public async Task<PlanChangePreview> PreviewImmediateMigrationAsync(int subscriptionId, string currentPlanHandle, string targetProductHandle, int targetProductId, decimal targetPlanPrice, CancellationToken cancellationToken = default)
    {
        var request = new MigrationPreviewRequest
        {
            Migration = new MigrationPreviewBody { ProductHandle = targetProductHandle, PreservePeriod = true }
        };

        var response = await SendAsync<MigrationPreviewWrapper>(
            HttpMethod.Post, $"subscriptions/{subscriptionId}/migrations/preview.json", request, cancellationToken);

        var m = response.Migration
            ?? throw new BillingProviderException("Provider returned an empty migration preview.");

        return new PlanChangePreview(
            subscriptionId,
            currentPlanHandle,
            targetProductHandle,
            targetProductId,
            PlanChangeTiming.Immediate,
            proratedChargeAmount: CentsToDollars(m.ChargeInCents),
            creditAmount: CentsToDollars(m.CreditAppliedInCents),
            paymentDueAmount: CentsToDollars(m.PaymentDueInCents),
            newPlanPrice: targetPlanPrice,
            effectiveDate: null);
    }

    public async Task<Subscription> MigrateProductAsync(int subscriptionId, string targetProductHandle, CancellationToken cancellationToken = default)
    {
        var request = new MigrationRequest
        {
            Migration = new MigrationBody { ProductHandle = targetProductHandle, PreservePeriod = true }
        };

        var response = await SendAsync<SubscriptionWrapper>(
            HttpMethod.Post, $"subscriptions/{subscriptionId}/migrations.json", request, cancellationToken);
        return MapSubscription(response);
    }

    public async Task<Subscription> ChangeProductAtRenewalAsync(int subscriptionId, string targetProductHandle, CancellationToken cancellationToken = default)
    {
        var request = new UpdateSubscriptionRequest
        {
            Subscription = new UpdateSubscriptionBody { ProductHandle = targetProductHandle, ProductChangeDelayed = true }
        };

        var response = await SendAsync<SubscriptionWrapper>(
            HttpMethod.Put, $"subscriptions/{subscriptionId}.json", request, cancellationToken);
        return MapSubscription(response);
    }

    public async Task<Subscription> PauseAsync(int subscriptionId, CancellationToken cancellationToken = default)
    {
        var response = await SendAsync<SubscriptionWrapper>(
            HttpMethod.Post, $"subscriptions/{subscriptionId}/hold.json", body: null, cancellationToken);
        return MapSubscription(response);
    }

    public async Task<Subscription> ResumeAsync(int subscriptionId, CancellationToken cancellationToken = default)
    {
        var response = await SendAsync<SubscriptionWrapper>(
            HttpMethod.Post, $"subscriptions/{subscriptionId}/resume.json", body: null, cancellationToken);
        return MapSubscription(response);
    }

    public async Task<Subscription> CancelImmediatelyAsync(int subscriptionId, string? reason, CancellationToken cancellationToken = default)
    {
        var request = BuildCancellation(reason);
        var response = await SendAsync<SubscriptionWrapper>(
            HttpMethod.Delete, $"subscriptions/{subscriptionId}.json", request, cancellationToken);
        return MapSubscription(response);
    }

    public async Task<Subscription> CancelAtEndOfPeriodAsync(int subscriptionId, string? reason, CancellationToken cancellationToken = default)
    {
        // The delayed-cancel endpoint returns only a message; re-read the subscription so the
        // caller sees the refreshed state (cancel_at_end_of_period / delayed_cancel_at).
        var request = BuildCancellation(reason);
        await SendAsync<JsonElement>(
            HttpMethod.Post, $"subscriptions/{subscriptionId}/delayed_cancel.json", request, cancellationToken);

        return await GetSubscriptionAsync(subscriptionId, cancellationToken)
            ?? throw new BillingProviderException($"Subscription {subscriptionId} was not found after scheduling cancellation.");
    }

    public async Task<Subscription> ReactivateAsync(int subscriptionId, CancellationToken cancellationToken = default)
    {
        var response = await SendAsync<SubscriptionWrapper>(
            HttpMethod.Put, $"subscriptions/{subscriptionId}/reactivate.json", body: null, cancellationToken);
        return MapSubscription(response);
    }

    private static CancellationRequest? BuildCancellation(string? reason)
        => string.IsNullOrWhiteSpace(reason)
            ? null
            : new CancellationRequest { Subscription = new CancellationBody { CancellationMessage = reason } };

    // ---- HTTP plumbing -------------------------------------------------------------------

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.GetAsync(path, cancellationToken);
        await EnsureSuccessAsync(response, HttpMethod.Get, path, cancellationToken);
        return await ReadAsync<T>(response, path, cancellationToken);
    }

    private async Task<T?> GetOrNullAsync<T>(string path, CancellationToken cancellationToken) where T : class
    {
        using var response = await _httpClient.GetAsync(path, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccessAsync(response, HttpMethod.Get, path, cancellationToken);
        return await ReadAsync<T>(response, path, cancellationToken);
    }

    private async Task<TResponse> SendAsync<TResponse>(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, mediaType: null, JsonOptions);
        }

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, method, path, cancellationToken);
        return await ReadAsync<TResponse>(response, path, cancellationToken);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, string path, CancellationToken cancellationToken)
    {
        try
        {
            var value = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
            return value ?? throw new BillingProviderException($"Provider returned an empty response for '{path}'.");
        }
        catch (JsonException ex)
        {
            throw new BillingProviderException($"Failed to parse the provider response for '{path}': {ex.Message}", ex);
        }
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, HttpMethod method, string path, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await SafeReadBodyAsync(response, cancellationToken);
        throw new BillingProviderException(
            $"Maxio request {method} {path} failed with status {(int)response.StatusCode} ({response.StatusCode}). {body}".TrimEnd(),
            (int)response.StatusCode,
            body);
    }

    private static async Task<string> SafeReadBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return body.Length > 1000 ? body[..1000] : body;
        }
        catch
        {
            return string.Empty;
        }
    }

    // ---- Mapping -------------------------------------------------------------------------

    private static SubscriptionPlan MapPlan(ProductDto product) => new(
        product.Id,
        product.Handle ?? string.Empty,
        product.Name ?? string.Empty,
        CentsToDollars(product.PriceInCents),
        product.IntervalUnit ?? "month");

    private static Subscription MapSubscription(SubscriptionWrapper wrapper)
    {
        var s = wrapper.Subscription
            ?? throw new BillingProviderException("Provider returned an empty subscription payload.");

        return new Subscription(
            s.Id,
            MapStatus(s.State),
            s.State ?? string.Empty,
            s.Customer?.Id ?? 0,
            s.Customer?.Reference ?? s.Reference,
            s.Product?.Handle ?? string.Empty,
            s.Product?.Name ?? string.Empty,
            CentsToDollars(s.Product?.PriceInCents ?? 0),
            s.Product?.IntervalUnit ?? "month",
            s.CurrentPeriodEndsAt,
            s.CanceledAt,
            s.CancelAtEndOfPeriod ?? false,
            s.DelayedCancelAt,
            s.AutomaticallyResumeAt,
            s.NextProductHandle);
    }

    private static SubscriptionStatus MapStatus(string? state) => state switch
    {
        "active" => SubscriptionStatus.Active,
        "trialing" => SubscriptionStatus.Trialing,
        "pending" => SubscriptionStatus.Pending,
        "past_due" => SubscriptionStatus.PastDue,
        "suspended" => SubscriptionStatus.Suspended,
        "canceled" => SubscriptionStatus.Canceled,
        "expired" => SubscriptionStatus.Expired,
        "paused" => SubscriptionStatus.Paused,
        "unpaid" => SubscriptionStatus.Unpaid,
        "trial_ended" => SubscriptionStatus.TrialEnded,
        "on_hold" => SubscriptionStatus.OnHold,
        "awaiting_signup" => SubscriptionStatus.AwaitingSignup,
        _ => SubscriptionStatus.Unknown
    };

    private static decimal CentsToDollars(long cents) => cents / 100m;

    private static decimal? ParseDecimal(string? value)
        => decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var result) ? result : null;
}
