using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

namespace Microsoft.eShopWeb.ApplicationCore.Interfaces;

/// <summary>
/// The subscription use-case surface (mirrors <c>IOrderService</c>). Orchestrates the billing
/// client, validates input, applies the eShopOnWeb ↔ provider identity mapping, and publishes
/// in-process MediatR notifications on lifecycle changes.
/// </summary>
public interface ISubscriptionService
{
    /// <summary>UC1 step 1 — list available plans.</summary>
    Task<IReadOnlyCollection<SubscriptionPlan>> GetPlansAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// UC1 — ensures a provider customer exists for the user (idempotent on the reference) and
    /// enrolls them in the chosen plan. If an active subscription already exists for the user it is
    /// returned instead of creating a second enrollment. Publishes <c>SubscriptionActivated</c>.
    /// </summary>
    Task<Subscription> SubscribeAsync(string userReference, string email, string productHandle, CancellationToken cancellationToken = default);

    /// <summary>UC1 — the user's subscriptions (empty if the user has no provider customer yet).</summary>
    Task<IReadOnlyCollection<Subscription>> GetMySubscriptionsAsync(string userReference, CancellationToken cancellationToken = default);

    /// <summary>UC2 — records usage against a subscription's metered component and reads back the running total.</summary>
    Task<UsageResult> RecordUsageAsync(int subscriptionId, int quantity, string? memo, CancellationToken cancellationToken = default);

    /// <summary>
    /// UC2 — records one or more usage units against the user's active subscription. Returns null
    /// (best-effort) when the user has no active subscription, so it is safe to call from the
    /// order-placed hook without failing checkout.
    /// </summary>
    Task<UsageResult?> RecordUsageForUserAsync(string userReference, int quantity, string? memo, CancellationToken cancellationToken = default);

    /// <summary>UC2 — validates the configured component resolves to a metered-kind component.</summary>
    Task ValidateMeteredComponentAsync(CancellationToken cancellationToken = default);

    /// <summary>UC3 — previews the prorated (or next-renewal) cost of moving to another plan.</summary>
    Task<PlanChangePreview> PreviewPlanChangeAsync(int subscriptionId, string targetProductHandle, PlanChangeTiming timing, CancellationToken cancellationToken = default);

    /// <summary>
    /// UC3 — commits a plan change with the chosen timing. When <paramref name="confirmedSignature"/>
    /// is supplied (the signature of the preview the customer saw) the amounts are re-verified and the
    /// commit is rejected if the preview is stale. Publishes <c>SubscriptionPlanChanged</c>.
    /// </summary>
    Task<Subscription> ChangePlanAsync(int subscriptionId, string targetProductHandle, PlanChangeTiming timing, string? confirmedSignature, CancellationToken cancellationToken = default);

    /// <summary>UC4 — pause. Publishes <c>SubscriptionStateChanged</c>.</summary>
    Task<Subscription> PauseAsync(int subscriptionId, CancellationToken cancellationToken = default);

    /// <summary>UC4 — resume. Publishes <c>SubscriptionStateChanged</c>.</summary>
    Task<Subscription> ResumeAsync(int subscriptionId, CancellationToken cancellationToken = default);

    /// <summary>UC4 — cancel (immediate or end-of-period). Publishes <c>SubscriptionStateChanged</c>.</summary>
    Task<Subscription> CancelAsync(int subscriptionId, CancellationTiming timing, string? reason, CancellationToken cancellationToken = default);

    /// <summary>UC4 — reactivate a canceled subscription. Publishes <c>SubscriptionStateChanged</c>.</summary>
    Task<Subscription> ReactivateAsync(int subscriptionId, CancellationToken cancellationToken = default);
}
