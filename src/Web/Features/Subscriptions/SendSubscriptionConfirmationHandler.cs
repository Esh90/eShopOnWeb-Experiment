using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.eShopWeb.ApplicationCore.IntegrationEvents;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;

namespace Microsoft.eShopWeb.Web.Features.Subscriptions;

/// <summary>
/// UC1 in-process reaction: send a confirmation email when a subscription is activated, reusing
/// the repo's existing <see cref="IEmailSender"/> (a no-op stub in this sample). Best-effort (§2.5).
/// </summary>
public class SendSubscriptionConfirmationHandler : INotificationHandler<SubscriptionActivated>
{
    private readonly IEmailSender _emailSender;
    private readonly IAppLogger<SendSubscriptionConfirmationHandler> _logger;

    public SendSubscriptionConfirmationHandler(IEmailSender emailSender,
        IAppLogger<SendSubscriptionConfirmationHandler> logger)
    {
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task Handle(SubscriptionActivated notification, CancellationToken cancellationToken)
    {
        try
        {
            var s = notification.Subscription;
            await _emailSender.SendEmailAsync(
                notification.UserReference,
                "Your eShopOnWeb subscription is active",
                $"You are now subscribed to {s.ProductName} ({s.ProductPrice:C}/{s.Interval}). Next billing: {s.CurrentPeriodEndsAt:d}.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"Sending subscription confirmation to {notification.UserReference} failed: {ex.Message}");
        }
    }
}
