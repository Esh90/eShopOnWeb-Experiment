using System;

namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

/// <summary>
/// A customer's subscription as reflected from the billing provider.
///
/// The integration keeps the eShopOnWeb ↔ provider mapping <em>stateless</em> (§8 of the plan):
/// the link between the signed-in user and the provider is the customer <see cref="CustomerReference"/>
/// (the user's email/username), which is idempotent on the provider side. This model is therefore a
/// read projection of provider state rather than a persisted <c>BaseEntity</c>/<c>IAggregateRoot</c>.
/// </summary>
public class Subscription
{
    public Subscription(
        int id,
        SubscriptionStatus status,
        string rawState,
        int customerId,
        string? customerReference,
        string productHandle,
        string productName,
        decimal productPrice,
        string interval,
        DateTimeOffset? currentPeriodEndsAt,
        DateTimeOffset? canceledAt,
        bool cancelAtEndOfPeriod,
        DateTimeOffset? delayedCancelAt,
        DateTimeOffset? automaticallyResumeAt,
        string? nextProductHandle)
    {
        Id = id;
        Status = status;
        RawState = rawState;
        CustomerId = customerId;
        CustomerReference = customerReference;
        ProductHandle = productHandle;
        ProductName = productName;
        ProductPrice = productPrice;
        Interval = interval;
        CurrentPeriodEndsAt = currentPeriodEndsAt;
        CanceledAt = canceledAt;
        CancelAtEndOfPeriod = cancelAtEndOfPeriod;
        DelayedCancelAt = delayedCancelAt;
        AutomaticallyResumeAt = automaticallyResumeAt;
        NextProductHandle = nextProductHandle;
    }

    /// <summary>The provider's subscription id.</summary>
    public int Id { get; }

    /// <summary>Normalized lifecycle state.</summary>
    public SubscriptionStatus Status { get; }

    /// <summary>The provider's raw state string, preserved for display/diagnostics.</summary>
    public string RawState { get; }

    public int CustomerId { get; }

    /// <summary>The eShopOnWeb user reference (email/username) that owns this subscription.</summary>
    public string? CustomerReference { get; }

    public string ProductHandle { get; }
    public string ProductName { get; }

    /// <summary>Recurring plan price, in dollars.</summary>
    public decimal ProductPrice { get; }

    public string Interval { get; }

    public DateTimeOffset? CurrentPeriodEndsAt { get; }
    public DateTimeOffset? CanceledAt { get; }

    /// <summary>True when an end-of-period cancellation is pending.</summary>
    public bool CancelAtEndOfPeriod { get; }

    /// <summary>When set, the subscription is scheduled to cancel at this time (delayed cancel).</summary>
    public DateTimeOffset? DelayedCancelAt { get; }

    /// <summary>When set (on-hold subscriptions), the time billing will automatically resume.</summary>
    public DateTimeOffset? AutomaticallyResumeAt { get; }

    /// <summary>When a delayed product change is scheduled, the handle taking effect next renewal.</summary>
    public string? NextProductHandle { get; }
}
