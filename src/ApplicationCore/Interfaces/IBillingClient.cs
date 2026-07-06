using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

namespace Microsoft.eShopWeb.ApplicationCore.Interfaces;

/// <summary>
/// Provider-agnostic seam to the recurring-billing provider. This is the single abstraction
/// the domain depends on; the one concrete implementation lives in Infrastructure and is the
/// only place that talks to the provider over HTTP (mirrors <c>IEmailSender</c>/<c>EmailSender</c>).
///
/// All plan/product identity is expressed with the stable API <em>handle</em>; the concrete
/// client resolves handles, the configured product family, and the metered component internally,
/// so the domain never sees provider configuration. All money is in dollars.
/// </summary>
public interface IBillingClient
{
    /// <summary>Lists the plans available in the configured product family (UC1 step 1).</summary>
    Task<IReadOnlyCollection<SubscriptionPlan>> ListPlansAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns the provider customer id for the given reference, or null if none exists.</summary>
    Task<int?> FindCustomerIdByReferenceAsync(string reference, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a provider customer linked to the eShopOnWeb user reference. Creation is idempotent
    /// on the reference on the provider side (UC1 §4.4).
    /// </summary>
    Task<int> CreateCustomerAsync(string reference, string email, string firstName, string lastName, CancellationToken cancellationToken = default);

    /// <summary>Enrolls a customer in the given plan (UC1 step 4).</summary>
    Task<Subscription> CreateSubscriptionAsync(int customerId, string productHandle, CancellationToken cancellationToken = default);

    /// <summary>Lists all subscriptions belonging to a customer.</summary>
    Task<IReadOnlyCollection<Subscription>> ListCustomerSubscriptionsAsync(int customerId, CancellationToken cancellationToken = default);

    /// <summary>Reads a single subscription, or null if it does not exist.</summary>
    Task<Subscription?> GetSubscriptionAsync(int subscriptionId, CancellationToken cancellationToken = default);

    /// <summary>Reads the configured metered component (UC2 validation).</summary>
    Task<BillingComponent> GetMeteredComponentAsync(CancellationToken cancellationToken = default);

    /// <summary>Records usage against the configured metered component; returns the provider usage id (UC2).</summary>
    Task<int> RecordUsageAsync(int subscriptionId, int quantity, string? memo, CancellationToken cancellationToken = default);

    /// <summary>Reads the running period-to-date usage balance for the configured metered component (UC2).</summary>
    Task<int?> GetUsageBalanceAsync(int subscriptionId, CancellationToken cancellationToken = default);

    /// <summary>Previews an immediate, prorated plan change (UC3, "apply now").</summary>
    Task<PlanChangePreview> PreviewImmediateMigrationAsync(int subscriptionId, string currentPlanHandle, string targetProductHandle, int targetProductId, decimal targetPlanPrice, CancellationToken cancellationToken = default);

    /// <summary>Commits an immediate, prorated plan change (UC3, "apply now").</summary>
    Task<Subscription> MigrateProductAsync(int subscriptionId, string targetProductHandle, CancellationToken cancellationToken = default);

    /// <summary>Schedules a plan change for the next renewal, without proration (UC3, "at renewal").</summary>
    Task<Subscription> ChangeProductAtRenewalAsync(int subscriptionId, string targetProductHandle, CancellationToken cancellationToken = default);

    /// <summary>Pauses (holds) a subscription (UC4).</summary>
    Task<Subscription> PauseAsync(int subscriptionId, CancellationToken cancellationToken = default);

    /// <summary>Resumes a held subscription (UC4).</summary>
    Task<Subscription> ResumeAsync(int subscriptionId, CancellationToken cancellationToken = default);

    /// <summary>Cancels a subscription immediately (UC4).</summary>
    Task<Subscription> CancelImmediatelyAsync(int subscriptionId, string? reason, CancellationToken cancellationToken = default);

    /// <summary>Schedules an end-of-period cancellation and returns the refreshed subscription (UC4).</summary>
    Task<Subscription> CancelAtEndOfPeriodAsync(int subscriptionId, string? reason, CancellationToken cancellationToken = default);

    /// <summary>Reactivates a canceled subscription (UC4).</summary>
    Task<Subscription> ReactivateAsync(int subscriptionId, CancellationToken cancellationToken = default);
}
