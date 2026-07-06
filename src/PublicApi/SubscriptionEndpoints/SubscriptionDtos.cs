using System;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

namespace Microsoft.eShopWeb.PublicApi.SubscriptionEndpoints;

/// <summary>API projection of a subscription plan (UC1).</summary>
public class SubscriptionPlanDto
{
    public int Id { get; set; }
    public string Handle { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string Interval { get; set; } = string.Empty;

    public static SubscriptionPlanDto From(SubscriptionPlan plan) => new()
    {
        Id = plan.Id,
        Handle = plan.Handle,
        Name = plan.Name,
        Price = plan.Price,
        Interval = plan.Interval
    };
}

/// <summary>API projection of a customer subscription.</summary>
public class SubscriptionDto
{
    public int Id { get; set; }
    public string State { get; set; } = string.Empty;
    public string PlanHandle { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string Interval { get; set; } = string.Empty;
    public DateTimeOffset? CurrentPeriodEndsAt { get; set; }
    public bool CancelAtEndOfPeriod { get; set; }
    public DateTimeOffset? DelayedCancelAt { get; set; }
    public string? NextPlanHandle { get; set; }

    public static SubscriptionDto From(Subscription s) => new()
    {
        Id = s.Id,
        State = s.RawState,
        PlanHandle = s.ProductHandle,
        PlanName = s.ProductName,
        Price = s.ProductPrice,
        Interval = s.Interval,
        CurrentPeriodEndsAt = s.CurrentPeriodEndsAt,
        CancelAtEndOfPeriod = s.CancelAtEndOfPeriod,
        DelayedCancelAt = s.DelayedCancelAt,
        NextPlanHandle = s.NextProductHandle
    };
}

/// <summary>API projection of a recorded-usage result (UC2).</summary>
public class UsageResultDto
{
    public int SubscriptionId { get; set; }
    public int RecordedQuantity { get; set; }
    public string? Memo { get; set; }
    public int? PeriodToDateTotal { get; set; }
    public bool PeriodToDateTotalAvailable { get; set; }

    public static UsageResultDto From(UsageResult r) => new()
    {
        SubscriptionId = r.SubscriptionId,
        RecordedQuantity = r.RecordedQuantity,
        Memo = r.Memo,
        PeriodToDateTotal = r.PeriodToDateTotal,
        PeriodToDateTotalAvailable = r.PeriodToDateTotalAvailable
    };
}

/// <summary>API projection of a plan-change preview (UC3).</summary>
public class PlanChangePreviewDto
{
    public int SubscriptionId { get; set; }
    public string CurrentPlanHandle { get; set; } = string.Empty;
    public string TargetPlanHandle { get; set; } = string.Empty;
    public string Timing { get; set; } = string.Empty;
    public decimal ProratedChargeAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public decimal PaymentDueAmount { get; set; }
    public decimal NewPlanPrice { get; set; }
    public DateTimeOffset? EffectiveDate { get; set; }
    public string Signature { get; set; } = string.Empty;

    public static PlanChangePreviewDto From(PlanChangePreview p) => new()
    {
        SubscriptionId = p.SubscriptionId,
        CurrentPlanHandle = p.CurrentPlanHandle,
        TargetPlanHandle = p.TargetPlanHandle,
        Timing = p.Timing.ToString(),
        ProratedChargeAmount = p.ProratedChargeAmount,
        CreditAmount = p.CreditAmount,
        PaymentDueAmount = p.PaymentDueAmount,
        NewPlanPrice = p.NewPlanPrice,
        EffectiveDate = p.EffectiveDate,
        Signature = p.Signature
    };
}
