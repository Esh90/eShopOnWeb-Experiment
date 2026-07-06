using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.eShopWeb.ApplicationCore.IntegrationEvents;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;

namespace Microsoft.eShopWeb.Web.Features.Subscriptions;

/// <summary>
/// UC2 "automatic" usage: when an order is placed, record one metered usage unit against the
/// buyer's active subscription. Best-effort (§2.5) — if the buyer has no active subscription, or
/// the provider call fails, checkout must still succeed, so all failures are swallowed and logged.
/// </summary>
public class RecordUsageOnOrderCreatedHandler : INotificationHandler<OrderCreated>
{
    private readonly ISubscriptionService _subscriptionService;
    private readonly IAppLogger<RecordUsageOnOrderCreatedHandler> _logger;

    public RecordUsageOnOrderCreatedHandler(ISubscriptionService subscriptionService,
        IAppLogger<RecordUsageOnOrderCreatedHandler> logger)
    {
        _subscriptionService = subscriptionService;
        _logger = logger;
    }

    public async Task Handle(OrderCreated notification, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _subscriptionService.RecordUsageForUserAsync(
                notification.BuyerId, 1, "Order placed on eShopOnWeb", cancellationToken);

            if (result is null)
            {
                _logger.LogInformation($"Order placed by {notification.BuyerId}: no active subscription, no usage recorded.");
            }
            else
            {
                _logger.LogInformation($"Order placed by {notification.BuyerId}: recorded 1 usage unit on subscription {result.SubscriptionId}.");
            }
        }
        catch (Exception ex)
        {
            // Best-effort: never fail checkout because of usage metering.
            _logger.LogWarning($"Recording order-placed usage for {notification.BuyerId} failed: {ex.Message}");
        }
    }
}
