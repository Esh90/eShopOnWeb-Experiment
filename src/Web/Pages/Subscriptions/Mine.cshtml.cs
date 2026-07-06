using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ardalis.GuardClauses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;

namespace Microsoft.eShopWeb.Web.Pages.Subscriptions;

/// <summary>
/// UC1/UC2/UC3/UC4 management surface — the signed-in customer's subscriptions with actions to
/// record usage, preview/commit a plan change, and pause/resume/cancel/reactivate. Cookie-authenticated.
/// </summary>
[Authorize]
public class MineModel : PageModel
{
    private readonly ISubscriptionService _subscriptionService;

    public MineModel(ISubscriptionService subscriptionService)
    {
        _subscriptionService = subscriptionService;
    }

    public IReadOnlyCollection<Subscription> Subscriptions { get; private set; } = Array.Empty<Subscription>();
    public IReadOnlyCollection<SubscriptionPlan> Plans { get; private set; } = Array.Empty<SubscriptionPlan>();

    /// <summary>Set after a preview request so the confirm step can be rendered inline (UC3).</summary>
    public PlanChangePreview? Preview { get; private set; }

    public UsageResult? LastUsage { get; private set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public string? ErrorMessage { get; private set; }

    private string UserReference => User.Identity?.Name!;

    public async Task OnGetAsync()
    {
        await LoadAsync();
    }

    public async Task<IActionResult> OnPostPreviewAsync(int subscriptionId, string targetPlanHandle, string timing)
    {
        if (!await EnsureOwnedAsync(subscriptionId))
        {
            return Forbid();
        }

        try
        {
            Preview = await _subscriptionService.PreviewPlanChangeAsync(subscriptionId, targetPlanHandle, ParseTiming(timing));
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostChangePlanAsync(int subscriptionId, string targetPlanHandle, string timing, string? signature)
    {
        if (!await EnsureOwnedAsync(subscriptionId))
        {
            return Forbid();
        }

        try
        {
            var updated = await _subscriptionService.ChangePlanAsync(subscriptionId, targetPlanHandle, ParseTiming(timing), signature);
            StatusMessage = ParseTiming(timing) == PlanChangeTiming.Immediate
                ? $"Plan changed to {updated.ProductName} (effective now)."
                : $"Plan change to {targetPlanHandle} scheduled for the next renewal.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            await LoadAsync();
            return Page();
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostPauseAsync(int subscriptionId) => await TransitionAsync(subscriptionId, s => _subscriptionService.PauseAsync(s), "paused");

    public async Task<IActionResult> OnPostResumeAsync(int subscriptionId) => await TransitionAsync(subscriptionId, s => _subscriptionService.ResumeAsync(s), "resumed");

    public async Task<IActionResult> OnPostReactivateAsync(int subscriptionId) => await TransitionAsync(subscriptionId, s => _subscriptionService.ReactivateAsync(s), "reactivated");

    public async Task<IActionResult> OnPostCancelAsync(int subscriptionId, string cancelTiming)
    {
        var timing = string.Equals(cancelTiming, "EndOfPeriod", StringComparison.OrdinalIgnoreCase)
            ? CancellationTiming.EndOfPeriod
            : CancellationTiming.Immediate;
        return await TransitionAsync(subscriptionId,
            s => _subscriptionService.CancelAsync(s, timing, "Canceled from the eShopOnWeb storefront"),
            timing == CancellationTiming.EndOfPeriod ? "scheduled to cancel at period end" : "canceled");
    }

    public async Task<IActionResult> OnPostRecordUsageAsync(int subscriptionId, int quantity)
    {
        if (!await EnsureOwnedAsync(subscriptionId))
        {
            return Forbid();
        }

        try
        {
            LastUsage = await _subscriptionService.RecordUsageAsync(subscriptionId, quantity, "Reported from the eShopOnWeb storefront");
            StatusMessage = LastUsage.PeriodToDateTotalAvailable
                ? $"Recorded {LastUsage.RecordedQuantity} unit(s). Period-to-date total: {LastUsage.PeriodToDateTotal}. This will appear on the next renewal invoice."
                : $"Recorded {LastUsage.RecordedQuantity} unit(s). (Running total unavailable right now.)";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            await LoadAsync();
            return Page();
        }

        return RedirectToPage();
    }

    private async Task<IActionResult> TransitionAsync(int subscriptionId, Func<int, Task<Subscription>> action, string pastTense)
    {
        if (!await EnsureOwnedAsync(subscriptionId))
        {
            return Forbid();
        }

        try
        {
            var updated = await action(subscriptionId);
            StatusMessage = $"Subscription {updated.Id} {pastTense} (now {updated.RawState}).";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            await LoadAsync();
            return Page();
        }

        return RedirectToPage();
    }

    private async Task LoadAsync()
    {
        try
        {
            Subscriptions = await _subscriptionService.GetMySubscriptionsAsync(UserReference);
            Plans = await _subscriptionService.GetPlansAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage ??= $"Unable to load your subscriptions right now: {ex.Message}";
        }
    }

    private async Task<bool> EnsureOwnedAsync(int subscriptionId)
    {
        Guard.Against.NullOrEmpty(User.Identity?.Name, nameof(User.Identity.Name));
        var mine = await _subscriptionService.GetMySubscriptionsAsync(UserReference);
        return mine.Any(s => s.Id == subscriptionId);
    }

    private static PlanChangeTiming ParseTiming(string? timing)
        => string.Equals(timing, "NextRenewal", StringComparison.OrdinalIgnoreCase)
            ? PlanChangeTiming.NextRenewal
            : PlanChangeTiming.Immediate;
}
