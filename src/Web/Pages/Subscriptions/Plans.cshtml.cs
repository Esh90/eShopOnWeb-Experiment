using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ardalis.GuardClauses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;

namespace Microsoft.eShopWeb.Web.Pages.Subscriptions;

/// <summary>
/// UC1 — browse available plans and subscribe. Cookie-authenticated (the storefront customer),
/// mirroring the Basket/Checkout pages.
/// </summary>
[Authorize]
public class PlansModel : PageModel
{
    private readonly ISubscriptionService _subscriptionService;

    public PlansModel(ISubscriptionService subscriptionService)
    {
        _subscriptionService = subscriptionService;
    }

    public IReadOnlyCollection<SubscriptionPlan> Plans { get; private set; } = Array.Empty<SubscriptionPlan>();

    public string? ErrorMessage { get; private set; }

    public async Task OnGetAsync()
    {
        await LoadPlansAsync();
    }

    public async Task<IActionResult> OnPostSubscribeAsync(string planHandle)
    {
        Guard.Against.NullOrEmpty(User.Identity?.Name, nameof(User.Identity.Name));

        try
        {
            var subscription = await _subscriptionService.SubscribeAsync(User.Identity!.Name!, User.Identity.Name!, planHandle);
            TempData["StatusMessage"] = $"You are subscribed to {subscription.ProductName} ({subscription.RawState}).";
            return RedirectToPage("Mine");
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            await LoadPlansAsync();
            return Page();
        }
    }

    private async Task LoadPlansAsync()
    {
        try
        {
            Plans = await _subscriptionService.GetPlansAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Unable to load plans right now: {ex.Message}";
        }
    }
}
