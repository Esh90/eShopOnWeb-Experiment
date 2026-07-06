namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

/// <summary>
/// Provider-agnostic subscription lifecycle state. Mirrors the states exposed by the
/// billing provider, normalized to the subset this integration reasons about. Any state
/// the provider reports that is not represented here maps to <see cref="Unknown"/>.
/// </summary>
public enum SubscriptionStatus
{
    Unknown = 0,
    Pending,
    Trialing,
    Active,
    PastDue,
    Suspended,
    Canceled,
    Expired,
    Paused,
    Unpaid,
    TrialEnded,
    OnHold,
    AwaitingSignup
}
