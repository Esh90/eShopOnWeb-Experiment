namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

/// <summary>When a plan change (UC3) takes effect.</summary>
public enum PlanChangeTiming
{
    /// <summary>Apply immediately with proration.</summary>
    Immediate = 0,

    /// <summary>Apply at the next renewal, with no proration.</summary>
    NextRenewal = 1
}
