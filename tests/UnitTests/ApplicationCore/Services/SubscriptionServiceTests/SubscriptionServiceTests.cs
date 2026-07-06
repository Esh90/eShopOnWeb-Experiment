using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;
using Microsoft.eShopWeb.ApplicationCore.Exceptions;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;
using Microsoft.eShopWeb.ApplicationCore.Services;
using NSubstitute;
using Xunit;

namespace Microsoft.eShopWeb.UnitTests.ApplicationCore.Services.SubscriptionServiceTests;

public class SubscriptionServiceTests
{
    private readonly IBillingClient _billingClient = Substitute.For<IBillingClient>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly IAppLogger<SubscriptionService> _logger = Substitute.For<IAppLogger<SubscriptionService>>();

    private SubscriptionService CreateService() => new(_billingClient, _publisher, _logger);

    private static SubscriptionPlan Plan(string handle, decimal price, int id = 1)
        => new(id, handle, handle, price, "month");

    private static Subscription Sub(int id, SubscriptionStatus status, string handle = "eshop-pro")
        => new(id, status, status.ToString().ToLowerInvariant(), 5, "user@x.com", handle, handle, 299m, "month",
            DateTimeOffset.Now.AddDays(30), null, false, null, null, null);

    [Fact]
    public async Task Subscribe_ReturnsExistingLiveSubscription_WithoutCreatingASecond()
    {
        var live = Sub(100, SubscriptionStatus.Active);
        _billingClient.ListPlansAsync(Arg.Any<CancellationToken>())
            .Returns(new List<SubscriptionPlan> { Plan("eshop-pro", 299m) });
        _billingClient.FindCustomerIdByReferenceAsync("user@x.com", Arg.Any<CancellationToken>()).Returns(5);
        _billingClient.ListCustomerSubscriptionsAsync(5, Arg.Any<CancellationToken>())
            .Returns(new List<Subscription> { live });

        var result = await CreateService().SubscribeAsync("user@x.com", "user@x.com", "eshop-pro");

        Assert.Equal(100, result.Id);
        await _billingClient.DidNotReceive().CreateSubscriptionAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Subscribe_FailsWhenPlanHandleDoesNotResolve()
    {
        _billingClient.ListPlansAsync(Arg.Any<CancellationToken>())
            .Returns(new List<SubscriptionPlan> { Plan("eshop-pro", 299m) });

        await Assert.ThrowsAsync<BillingProviderException>(
            () => CreateService().SubscribeAsync("user@x.com", "user@x.com", "does-not-exist"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task RecordUsage_RejectsNonPositiveQuantity(int quantity)
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => CreateService().RecordUsageAsync(1, quantity, "memo"));
    }

    [Fact]
    public async Task Pause_RejectsIllegalTransitionFromCanceled()
    {
        _billingClient.GetSubscriptionAsync(1, Arg.Any<CancellationToken>())
            .Returns(Sub(1, SubscriptionStatus.Canceled));

        await Assert.ThrowsAsync<BillingProviderException>(() => CreateService().PauseAsync(1));
        await _billingClient.DidNotReceive().PauseAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reactivate_RejectsWhenAlreadyActive()
    {
        _billingClient.GetSubscriptionAsync(1, Arg.Any<CancellationToken>())
            .Returns(Sub(1, SubscriptionStatus.Active));

        await Assert.ThrowsAsync<BillingProviderException>(() => CreateService().ReactivateAsync(1));
    }

    [Fact]
    public async Task ChangePlan_RejectsStalePreviewSignature()
    {
        _billingClient.GetSubscriptionAsync(1, Arg.Any<CancellationToken>())
            .Returns(Sub(1, SubscriptionStatus.Active, "basic-plan"));
        _billingClient.ListPlansAsync(Arg.Any<CancellationToken>())
            .Returns(new List<SubscriptionPlan> { Plan("eshop-pro", 299m, 7111477) });

        // Confirmed signature that does not match the freshly computed one -> stale.
        await Assert.ThrowsAsync<BillingProviderException>(
            () => CreateService().ChangePlanAsync(1, "eshop-pro", PlanChangeTiming.NextRenewal, "STALE|signature"));

        await _billingClient.DidNotReceive().ChangeProductAtRenewalAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ChangePlan_RejectsNoOpSamePlan()
    {
        _billingClient.GetSubscriptionAsync(1, Arg.Any<CancellationToken>())
            .Returns(Sub(1, SubscriptionStatus.Active, "eshop-pro"));
        _billingClient.ListPlansAsync(Arg.Any<CancellationToken>())
            .Returns(new List<SubscriptionPlan> { Plan("eshop-pro", 299m, 7111477) });

        await Assert.ThrowsAsync<ArgumentException>(
            () => CreateService().ChangePlanAsync(1, "eshop-pro", PlanChangeTiming.Immediate, null));
    }
}
