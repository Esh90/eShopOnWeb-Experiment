using MediatR;

namespace Microsoft.eShopWeb.ApplicationCore.IntegrationEvents;

/// <summary>
/// In-process notification published when an order is placed (§8 UC2 trigger). A handler turns
/// this into "one order placed → one billable usage unit" against the buyer's subscription.
/// Best-effort and in-process only (§2.5) — a handler failure must never fail checkout.
/// </summary>
public class OrderCreated : INotification
{
    public OrderCreated(string buyerId)
    {
        BuyerId = buyerId;
    }

    /// <summary>The order's buyer id — the eShopOnWeb user reference (email/username).</summary>
    public string BuyerId { get; }
}
