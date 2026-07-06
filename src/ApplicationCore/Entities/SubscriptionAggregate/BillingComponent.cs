namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

/// <summary>
/// A billing-provider component (the metered pay-as-you-go add-on). Used by the usage
/// validation in UC2 to confirm the configured component is of metered kind before any
/// usage is recorded.
/// </summary>
public class BillingComponent
{
    public BillingComponent(int id, string handle, string name, string kind, string? pricingScheme, decimal? unitPrice)
    {
        Id = id;
        Handle = handle;
        Name = name;
        Kind = kind;
        PricingScheme = pricingScheme;
        UnitPrice = unitPrice;
    }

    public int Id { get; }
    public string Handle { get; }
    public string Name { get; }

    /// <summary>The provider's component kind (e.g. <c>metered_component</c>).</summary>
    public string Kind { get; }

    public string? PricingScheme { get; }

    /// <summary>Per-unit price in dollars, when applicable.</summary>
    public decimal? UnitPrice { get; }

    public bool IsMetered => string.Equals(Kind, "metered_component", System.StringComparison.OrdinalIgnoreCase);
}
