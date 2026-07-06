using MediatR;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

namespace Microsoft.eShopWeb.ApplicationCore.IntegrationEvents;

/// <summary>
/// In-process notification published after a subscription's plan is changed (UC3).
/// Best-effort, in-process only (§2.5).
/// </summary>
public class SubscriptionPlanChanged : INotification
{
    public SubscriptionPlanChanged(Subscription subscription, string oldPlanHandle, string newPlanHandle, PlanChangeTiming timing)
    {
        Subscription = subscription;
        OldPlanHandle = oldPlanHandle;
        NewPlanHandle = newPlanHandle;
        Timing = timing;
    }

    public Subscription Subscription { get; }
    public string OldPlanHandle { get; }
    public string NewPlanHandle { get; }
    public PlanChangeTiming Timing { get; }
}
