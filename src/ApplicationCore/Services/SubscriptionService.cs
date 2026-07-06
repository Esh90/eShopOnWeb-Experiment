using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ardalis.GuardClauses;
using MediatR;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;
using Microsoft.eShopWeb.ApplicationCore.Exceptions;
using Microsoft.eShopWeb.ApplicationCore.IntegrationEvents;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;

namespace Microsoft.eShopWeb.ApplicationCore.Services;

/// <summary>
/// Orchestrates the subscription use cases (mirrors <c>OrderService</c>): validates input,
/// drives the provider-agnostic <see cref="IBillingClient"/>, applies the stateless eShopOnWeb ↔
/// provider identity mapping (idempotent on the user reference), and publishes in-process MediatR
/// notifications after a successful provider call.
/// </summary>
public class SubscriptionService : ISubscriptionService
{
    private readonly IBillingClient _billingClient;
    private readonly IPublisher _publisher;
    private readonly IAppLogger<SubscriptionService> _logger;

    public SubscriptionService(IBillingClient billingClient, IPublisher publisher, IAppLogger<SubscriptionService> logger)
    {
        _billingClient = billingClient;
        _publisher = publisher;
        _logger = logger;
    }

    public Task<IReadOnlyCollection<SubscriptionPlan>> GetPlansAsync(CancellationToken cancellationToken = default)
        => _billingClient.ListPlansAsync(cancellationToken);

    public async Task<Subscription> SubscribeAsync(string userReference, string email, string productHandle, CancellationToken cancellationToken = default)
    {
        Guard.Against.NullOrEmpty(userReference, nameof(userReference));
        Guard.Against.NullOrEmpty(productHandle, nameof(productHandle));

        // Fail fast if the configured plan handle does not resolve (stale IDs / reseeded sandbox).
        var plans = await _billingClient.ListPlansAsync(cancellationToken);
        if (plans.All(p => !string.Equals(p.Handle, productHandle, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BillingProviderException(
                $"Plan '{productHandle}' is not available in the configured product family. Verify the sandbox seed (UC0) and configuration.");
        }

        // Ensure a provider customer exists for this user (idempotent on the reference).
        var customerId = await _billingClient.FindCustomerIdByReferenceAsync(userReference, cancellationToken);
        if (customerId is null)
        {
            var (firstName, lastName) = SplitName(userReference, email);
            customerId = await _billingClient.CreateCustomerAsync(userReference, email, firstName, lastName, cancellationToken);
        }

        // Idempotency: if the customer already has a live subscription, return it rather than
        // creating a second enrollment (UC1 duplicate-subscribe scenario).
        var existing = await _billingClient.ListCustomerSubscriptionsAsync(customerId.Value, cancellationToken);
        var live = existing.FirstOrDefault(IsLive);
        if (live is not null)
        {
            _logger.LogInformation($"Subscribe: returning existing live subscription {live.Id} for user {userReference}.");
            return live;
        }

        var subscription = await _billingClient.CreateSubscriptionAsync(customerId.Value, productHandle, cancellationToken);

        await PublishBestEffortAsync(new SubscriptionActivated(subscription, userReference), cancellationToken);

        return subscription;
    }

    public async Task<IReadOnlyCollection<Subscription>> GetMySubscriptionsAsync(string userReference, CancellationToken cancellationToken = default)
    {
        Guard.Against.NullOrEmpty(userReference, nameof(userReference));

        var customerId = await _billingClient.FindCustomerIdByReferenceAsync(userReference, cancellationToken);
        if (customerId is null)
        {
            return Array.Empty<Subscription>();
        }

        return await _billingClient.ListCustomerSubscriptionsAsync(customerId.Value, cancellationToken);
    }

    public async Task ValidateMeteredComponentAsync(CancellationToken cancellationToken = default)
    {
        var component = await _billingClient.GetMeteredComponentAsync(cancellationToken);
        if (!component.IsMetered)
        {
            throw new BillingProviderException(
                $"Configured component '{component.Handle}' is of kind '{component.Kind}', not metered. Fix the sandbox seed (UC0) before recording usage.");
        }
    }

    public async Task<UsageResult> RecordUsageAsync(int subscriptionId, int quantity, string? memo, CancellationToken cancellationToken = default)
    {
        if (quantity <= 0)
        {
            throw new ArgumentException("Usage quantity must be a positive number.", nameof(quantity));
        }

        // Refuse to record unless the configured component is genuinely metered (UC2 precondition).
        await ValidateMeteredComponentAsync(cancellationToken);

        var subscription = await _billingClient.GetSubscriptionAsync(subscriptionId, cancellationToken)
            ?? throw new BillingProviderException($"Subscription {subscriptionId} was not found.");

        if (!IsLive(subscription))
        {
            throw new BillingProviderException(
                $"Subscription {subscriptionId} is '{subscription.RawState}', not active. Usage cannot be recorded.");
        }

        await _billingClient.RecordUsageAsync(subscriptionId, quantity, memo, cancellationToken);

        // Read back the running period-to-date total; if this fails the usage still stands (UC2).
        int? total = null;
        var totalAvailable = false;
        try
        {
            total = await _billingClient.GetUsageBalanceAsync(subscriptionId, cancellationToken);
            totalAvailable = true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"Usage recorded for subscription {subscriptionId} but reading the period-to-date total failed: {ex.Message}");
        }

        return new UsageResult(subscriptionId, quantity, memo, total, totalAvailable);
    }

    public async Task<UsageResult?> RecordUsageForUserAsync(string userReference, int quantity, string? memo, CancellationToken cancellationToken = default)
    {
        Guard.Against.NullOrEmpty(userReference, nameof(userReference));

        var customerId = await _billingClient.FindCustomerIdByReferenceAsync(userReference, cancellationToken);
        if (customerId is null)
        {
            return null;
        }

        var subscriptions = await _billingClient.ListCustomerSubscriptionsAsync(customerId.Value, cancellationToken);
        var live = subscriptions.FirstOrDefault(IsLive);
        if (live is null)
        {
            return null;
        }

        return await RecordUsageAsync(live.Id, quantity, memo, cancellationToken);
    }

    public async Task<PlanChangePreview> PreviewPlanChangeAsync(int subscriptionId, string targetProductHandle, PlanChangeTiming timing, CancellationToken cancellationToken = default)
    {
        Guard.Against.NullOrEmpty(targetProductHandle, nameof(targetProductHandle));

        var subscription = await _billingClient.GetSubscriptionAsync(subscriptionId, cancellationToken)
            ?? throw new BillingProviderException($"Subscription {subscriptionId} was not found.");

        return await BuildPreviewAsync(subscription, targetProductHandle, timing, cancellationToken);
    }

    public async Task<Subscription> ChangePlanAsync(int subscriptionId, string targetProductHandle, PlanChangeTiming timing, string? confirmedSignature, CancellationToken cancellationToken = default)
    {
        Guard.Against.NullOrEmpty(targetProductHandle, nameof(targetProductHandle));

        var subscription = await _billingClient.GetSubscriptionAsync(subscriptionId, cancellationToken)
            ?? throw new BillingProviderException($"Subscription {subscriptionId} was not found.");

        var oldHandle = subscription.ProductHandle;

        // Recompute the preview and reject if the caller's confirmed preview is stale (UC3).
        var freshPreview = await BuildPreviewAsync(subscription, targetProductHandle, timing, cancellationToken);
        if (!string.IsNullOrEmpty(confirmedSignature) && confirmedSignature != freshPreview.Signature)
        {
            throw new BillingProviderException(
                "The plan-change preview is out of date. Please review a fresh preview before confirming.");
        }

        var updated = timing == PlanChangeTiming.Immediate
            ? await _billingClient.MigrateProductAsync(subscriptionId, targetProductHandle, cancellationToken)
            : await _billingClient.ChangeProductAtRenewalAsync(subscriptionId, targetProductHandle, cancellationToken);

        await PublishBestEffortAsync(new SubscriptionPlanChanged(updated, oldHandle, targetProductHandle, timing), cancellationToken);

        return updated;
    }

    public async Task<Subscription> PauseAsync(int subscriptionId, CancellationToken cancellationToken = default)
    {
        var subscription = await GetForTransitionAsync(subscriptionId, cancellationToken);
        if (subscription.Status is not (SubscriptionStatus.Active or SubscriptionStatus.Trialing))
        {
            throw IllegalTransition(subscription, "pause", "active or trialing");
        }

        var updated = await _billingClient.PauseAsync(subscriptionId, cancellationToken);
        await PublishBestEffortAsync(new SubscriptionStateChanged(updated, subscription.Status, updated.Status), cancellationToken);
        return updated;
    }

    public async Task<Subscription> ResumeAsync(int subscriptionId, CancellationToken cancellationToken = default)
    {
        var subscription = await GetForTransitionAsync(subscriptionId, cancellationToken);
        if (subscription.Status is not (SubscriptionStatus.OnHold or SubscriptionStatus.Paused))
        {
            throw IllegalTransition(subscription, "resume", "on-hold");
        }

        var updated = await _billingClient.ResumeAsync(subscriptionId, cancellationToken);
        await PublishBestEffortAsync(new SubscriptionStateChanged(updated, subscription.Status, updated.Status), cancellationToken);
        return updated;
    }

    public async Task<Subscription> CancelAsync(int subscriptionId, CancellationTiming timing, string? reason, CancellationToken cancellationToken = default)
    {
        var subscription = await GetForTransitionAsync(subscriptionId, cancellationToken);
        if (subscription.Status is SubscriptionStatus.Canceled or SubscriptionStatus.Expired)
        {
            throw IllegalTransition(subscription, "cancel", "a live state");
        }

        var updated = timing == CancellationTiming.Immediate
            ? await _billingClient.CancelImmediatelyAsync(subscriptionId, reason, cancellationToken)
            : await _billingClient.CancelAtEndOfPeriodAsync(subscriptionId, reason, cancellationToken);

        await PublishBestEffortAsync(new SubscriptionStateChanged(updated, subscription.Status, updated.Status), cancellationToken);
        return updated;
    }

    public async Task<Subscription> ReactivateAsync(int subscriptionId, CancellationToken cancellationToken = default)
    {
        var subscription = await GetForTransitionAsync(subscriptionId, cancellationToken);
        if (subscription.Status is not (SubscriptionStatus.Canceled or SubscriptionStatus.Expired))
        {
            throw IllegalTransition(subscription, "reactivate", "canceled");
        }

        var updated = await _billingClient.ReactivateAsync(subscriptionId, cancellationToken);
        await PublishBestEffortAsync(new SubscriptionStateChanged(updated, subscription.Status, updated.Status), cancellationToken);
        return updated;
    }

    private async Task<PlanChangePreview> BuildPreviewAsync(Subscription subscription, string targetProductHandle, PlanChangeTiming timing, CancellationToken cancellationToken)
    {
        if (string.Equals(subscription.ProductHandle, targetProductHandle, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The target plan is the same as the current plan.", nameof(targetProductHandle));
        }

        if (subscription.Status is not (SubscriptionStatus.Active or SubscriptionStatus.Trialing))
        {
            throw new BillingProviderException(
                $"Subscription {subscription.Id} is '{subscription.RawState}'. Reactivate it before changing plans.");
        }

        var plans = await _billingClient.ListPlansAsync(cancellationToken);
        var target = plans.FirstOrDefault(p => string.Equals(p.Handle, targetProductHandle, StringComparison.OrdinalIgnoreCase))
            ?? throw new BillingProviderException(
                $"Target plan '{targetProductHandle}' is not available. Verify the sandbox seed (UC0) and configuration.");

        if (timing == PlanChangeTiming.Immediate)
        {
            return await _billingClient.PreviewImmediateMigrationAsync(
                subscription.Id, subscription.ProductHandle, targetProductHandle, target.Id, target.Price, cancellationToken);
        }

        // At-renewal: the new plan price takes effect next period, with no proration.
        return new PlanChangePreview(
            subscription.Id,
            subscription.ProductHandle,
            targetProductHandle,
            target.Id,
            PlanChangeTiming.NextRenewal,
            proratedChargeAmount: 0m,
            creditAmount: 0m,
            paymentDueAmount: 0m,
            newPlanPrice: target.Price,
            effectiveDate: subscription.CurrentPeriodEndsAt);
    }

    private async Task<Subscription> GetForTransitionAsync(int subscriptionId, CancellationToken cancellationToken)
        => await _billingClient.GetSubscriptionAsync(subscriptionId, cancellationToken)
            ?? throw new BillingProviderException($"Subscription {subscriptionId} was not found.");

    private async Task PublishBestEffortAsync(INotification notification, CancellationToken cancellationToken)
    {
        // Best-effort, in-process eventing (§2.5): a handler failure must not roll back the
        // successful provider call, so publication is isolated.
        try
        {
            await _publisher.Publish(notification, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"Publishing {notification.GetType().Name} failed (best-effort eventing): {ex.Message}");
        }
    }

    private static BillingProviderException IllegalTransition(Subscription subscription, string action, string legalFrom)
        => new($"Cannot {action} subscription {subscription.Id}: it is '{subscription.RawState}'. This action is only valid from a {legalFrom} state.");

    private static bool IsLive(Subscription subscription)
        => subscription.Status is SubscriptionStatus.Active or SubscriptionStatus.Trialing;

    private static (string firstName, string lastName) SplitName(string userReference, string email)
    {
        var source = !string.IsNullOrWhiteSpace(email) ? email : userReference;
        var local = source.Contains('@') ? source[..source.IndexOf('@')] : source;
        var first = string.IsNullOrWhiteSpace(local) ? "eShopOnWeb" : local;
        return (first, "eShopOnWeb");
    }
}
