namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

/// <summary>When a cancellation (UC4) takes effect.</summary>
public enum CancellationTiming
{
    /// <summary>Cancel now.</summary>
    Immediate = 0,

    /// <summary>Cancel at the end of the current billing period.</summary>
    EndOfPeriod = 1
}
