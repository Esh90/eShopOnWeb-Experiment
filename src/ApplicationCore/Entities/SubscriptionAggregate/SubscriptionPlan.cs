using Ardalis.GuardClauses;

namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

/// <summary>
/// A recurring plan a customer can subscribe to (a billing-provider "product").
/// This is a read-only projection of provider data — it is not persisted in eShopOnWeb
/// (the userId ↔ billing mapping is stateless, idempotent on the customer reference).
/// </summary>
public class SubscriptionPlan
{
    public SubscriptionPlan(int id, string handle, string name, decimal price, string interval)
    {
        Guard.Against.NullOrEmpty(handle, nameof(handle));
        Guard.Against.NullOrEmpty(name, nameof(name));

        Id = id;
        Handle = handle;
        Name = name;
        Price = price;
        Interval = interval;
    }

    /// <summary>The provider's numeric product id.</summary>
    public int Id { get; }

    /// <summary>The stable API handle (e.g. <c>eshop-pro</c>).</summary>
    public string Handle { get; }

    /// <summary>Human-readable plan name (e.g. <c>Pro Plan</c>).</summary>
    public string Name { get; }

    /// <summary>Recurring price, in dollars.</summary>
    public decimal Price { get; }

    /// <summary>Billing interval unit (e.g. <c>month</c>).</summary>
    public string Interval { get; }
}
