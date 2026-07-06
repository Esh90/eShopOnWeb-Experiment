using System;

namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

/// <summary>
/// A preview of a plan change (UC3), shown to the customer before they commit. All monetary
/// values are in dollars. For <see cref="PlanChangeTiming.Immediate"/> the amounts come from the
/// provider's proration preview; for <see cref="PlanChangeTiming.NextRenewal"/> the charge is the
/// new plan price effective from the next period (no proration).
/// </summary>
public class PlanChangePreview
{
    public PlanChangePreview(
        int subscriptionId,
        string currentPlanHandle,
        string targetPlanHandle,
        int targetProductId,
        PlanChangeTiming timing,
        decimal proratedChargeAmount,
        decimal creditAmount,
        decimal paymentDueAmount,
        decimal newPlanPrice,
        DateTimeOffset? effectiveDate)
    {
        SubscriptionId = subscriptionId;
        CurrentPlanHandle = currentPlanHandle;
        TargetPlanHandle = targetPlanHandle;
        TargetProductId = targetProductId;
        Timing = timing;
        ProratedChargeAmount = proratedChargeAmount;
        CreditAmount = creditAmount;
        PaymentDueAmount = paymentDueAmount;
        NewPlanPrice = newPlanPrice;
        EffectiveDate = effectiveDate;
    }

    public int SubscriptionId { get; }
    public string CurrentPlanHandle { get; }
    public string TargetPlanHandle { get; }
    public int TargetProductId { get; }
    public PlanChangeTiming Timing { get; }

    /// <summary>Prorated charge for the new product (immediate timing).</summary>
    public decimal ProratedChargeAmount { get; }

    /// <summary>Prorated credit applied from the current product (immediate timing).</summary>
    public decimal CreditAmount { get; }

    /// <summary>Net amount due now (immediate timing).</summary>
    public decimal PaymentDueAmount { get; }

    /// <summary>The new plan's recurring price.</summary>
    public decimal NewPlanPrice { get; }

    /// <summary>When the change takes effect (next renewal for deferred changes).</summary>
    public DateTimeOffset? EffectiveDate { get; }

    /// <summary>
    /// A stable signature of the proration <em>basis</em> (subscription, target product, timing,
    /// and the recurring plan price), used to detect a stale preview at commit time (UC3 failure
    /// scenario). It deliberately excludes the exact prorated cents, which drift continuously with
    /// the clock — a few seconds elapsing between preview and confirm is not a basis change, whereas
    /// a changed target, timing, or plan price is, and correctly forces a fresh preview.
    /// </summary>
    public string Signature =>
        $"{SubscriptionId}|{TargetProductId}|{Timing}|{NewPlanPrice}";
}
