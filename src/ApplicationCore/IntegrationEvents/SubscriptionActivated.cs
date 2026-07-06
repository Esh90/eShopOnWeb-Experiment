using MediatR;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

namespace Microsoft.eShopWeb.ApplicationCore.IntegrationEvents;

/// <summary>
/// In-process notification published after a customer is successfully enrolled in a plan (UC1).
/// Delivery is best-effort and in-process only (§2.5) — there is no broker or outbox.
/// </summary>
public class SubscriptionActivated : INotification
{
    public SubscriptionActivated(Subscription subscription, string userReference)
    {
        Subscription = subscription;
        UserReference = userReference;
    }

    public Subscription Subscription { get; }
    public string UserReference { get; }
}
