using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;

namespace Microsoft.eShopWeb.ApplicationCore.IntegrationEvents.Handlers;

/// <summary>
/// Best-effort in-process audit handler for subscription lifecycle notifications (§2.5).
/// Writes an audit line via the repo's existing <see cref="IAppLogger{T}"/>. Lives in
/// ApplicationCore so it runs in every host (Web and PublicApi), since both compose MediatR
/// over the ApplicationCore assembly.
/// </summary>
public class SubscriptionEventLoggingHandler :
    INotificationHandler<SubscriptionActivated>,
    INotificationHandler<SubscriptionPlanChanged>,
    INotificationHandler<SubscriptionStateChanged>
{
    private readonly IAppLogger<SubscriptionEventLoggingHandler> _logger;

    public SubscriptionEventLoggingHandler(IAppLogger<SubscriptionEventLoggingHandler> logger)
    {
        _logger = logger;
    }

    public Task Handle(SubscriptionActivated notification, CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            $"Subscription activated: id={notification.Subscription.Id}, plan={notification.Subscription.ProductHandle}, user={notification.UserReference}, state={notification.Subscription.RawState}.");
        return Task.CompletedTask;
    }

    public Task Handle(SubscriptionPlanChanged notification, CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            $"Subscription plan changed: id={notification.Subscription.Id}, {notification.OldPlanHandle} -> {notification.NewPlanHandle}, timing={notification.Timing}.");
        return Task.CompletedTask;
    }

    public Task Handle(SubscriptionStateChanged notification, CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            $"Subscription state changed: id={notification.Subscription.Id}, {notification.OldStatus} -> {notification.NewStatus}.");
        return Task.CompletedTask;
    }
}
