using System;
using System.Text.Json.Serialization;

namespace Microsoft.eShopWeb.Infrastructure.Services.Maxio;

// Internal wire DTOs for the Maxio Advanced Billing JSON API. These stay inside Infrastructure —
// they are never exposed past IBillingClient, which returns provider-agnostic ApplicationCore
// models. Property names bind via a snake_case naming policy (see MaxioBillingClient).

internal sealed class ProductWrapper
{
    public ProductDto? Product { get; set; }
}

internal sealed class ProductDto
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string? Handle { get; set; }
    public long PriceInCents { get; set; }
    public int Interval { get; set; }
    public string? IntervalUnit { get; set; }
}

internal sealed class CustomerWrapper
{
    public CustomerDto? Customer { get; set; }
}

internal sealed class CustomerDto
{
    public int Id { get; set; }
    public string? Reference { get; set; }
    public string? Email { get; set; }
}

internal sealed class CreateCustomerRequest
{
    public CreateCustomerBody Customer { get; set; } = new();
}

internal sealed class CreateCustomerBody
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }
    public string? Reference { get; set; }
}

internal sealed class SubscriptionWrapper
{
    public SubscriptionDto? Subscription { get; set; }
}

internal sealed class SubscriptionDto
{
    public int Id { get; set; }
    public string? State { get; set; }
    public CustomerDto? Customer { get; set; }
    public ProductDto? Product { get; set; }
    public DateTimeOffset? CurrentPeriodEndsAt { get; set; }
    public DateTimeOffset? CanceledAt { get; set; }
    public bool? CancelAtEndOfPeriod { get; set; }
    public DateTimeOffset? DelayedCancelAt { get; set; }
    public DateTimeOffset? AutomaticallyResumeAt { get; set; }
    public string? NextProductHandle { get; set; }
    public string? Reference { get; set; }
}

internal sealed class CreateSubscriptionRequest
{
    public CreateSubscriptionBody Subscription { get; set; } = new();
}

internal sealed class CreateSubscriptionBody
{
    public int CustomerId { get; set; }
    public string? ProductHandle { get; set; }
}

internal sealed class ComponentWrapper
{
    public ComponentDto? Component { get; set; }
}

internal sealed class ComponentDto
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string? Handle { get; set; }
    public string? Kind { get; set; }
    public string? PricingScheme { get; set; }
    public string? UnitPrice { get; set; }
}

internal sealed class SubscriptionComponentWrapper
{
    public SubscriptionComponentDto? Component { get; set; }
}

internal sealed class SubscriptionComponentDto
{
    public string? Kind { get; set; }
    public int? UnitBalance { get; set; }
}

internal sealed class CreateUsageRequest
{
    public CreateUsageBody Usage { get; set; } = new();
}

internal sealed class CreateUsageBody
{
    public int Quantity { get; set; }
    public string? Memo { get; set; }
}

internal sealed class UsageResponseWrapper
{
    public UsageResponseDto? Usage { get; set; }
}

internal sealed class UsageResponseDto
{
    public long Id { get; set; }
}

internal sealed class MigrationPreviewRequest
{
    public MigrationPreviewBody Migration { get; set; } = new();
}

internal sealed class MigrationPreviewBody
{
    public string? ProductHandle { get; set; }
    public bool PreservePeriod { get; set; }
}

internal sealed class MigrationPreviewWrapper
{
    public MigrationPreviewDto? Migration { get; set; }
}

internal sealed class MigrationPreviewDto
{
    public long ProratedAdjustmentInCents { get; set; }
    public long ChargeInCents { get; set; }
    public long PaymentDueInCents { get; set; }
    public long CreditAppliedInCents { get; set; }
}

internal sealed class MigrationRequest
{
    public MigrationBody Migration { get; set; } = new();
}

internal sealed class MigrationBody
{
    public string? ProductHandle { get; set; }
    public bool PreservePeriod { get; set; }
}

internal sealed class UpdateSubscriptionRequest
{
    public UpdateSubscriptionBody Subscription { get; set; } = new();
}

internal sealed class UpdateSubscriptionBody
{
    public string? ProductHandle { get; set; }
    public bool ProductChangeDelayed { get; set; }
}

internal sealed class CancellationRequest
{
    public CancellationBody Subscription { get; set; } = new();
}

internal sealed class CancellationBody
{
    public string? CancellationMessage { get; set; }
    public string? ReasonCode { get; set; }
}
