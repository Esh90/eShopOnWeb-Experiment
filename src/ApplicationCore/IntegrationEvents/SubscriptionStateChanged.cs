using MediatR;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

namespace Microsoft.eShopWeb.ApplicationCore.IntegrationEvents;

/// <summary>
/// In-process notification published after a subscription lifecycle transition
/// (pause / resume / cancel / reactivate — UC4), carrying old → new state.
/// Best-effort, in-process only (§2.5).
/// </summary>
public class SubscriptionStateChanged : INotification
{
    public SubscriptionStateChanged(Subscription subscription, SubscriptionStatus oldStatus, SubscriptionStatus newStatus)
    {
        Subscription = subscription;
        OldStatus = oldStatus;
        NewStatus = newStatus;
    }

    public Subscription Subscription { get; }
    public SubscriptionStatus OldStatus { get; }
    public SubscriptionStatus NewStatus { get; }
}
