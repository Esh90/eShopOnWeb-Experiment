using System;
using System.Threading.Tasks;
using Ardalis.GuardClauses;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;
using Microsoft.eShopWeb.ApplicationCore.Exceptions;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;
using MinimalApi.Endpoint;

namespace Microsoft.eShopWeb.PublicApi.SubscriptionEndpoints;

/// <summary>
/// One surface for the four lifecycle actions (UC4): pause, resume, cancel (immediate or
/// end-of-period), reactivate.
/// </summary>
public class LifecycleEndpoint : IEndpoint<IResult, LifecycleRequest, ISubscriptionService>
{
    public void AddRoute(IEndpointRouteBuilder app)
    {
        app.MapPost("api/subscriptions/{subscriptionId}/lifecycle",
            [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)] async
            (int subscriptionId, LifecycleRequest request, ISubscriptionService subscriptionService) =>
            {
                request.SubscriptionId = subscriptionId;
                return await HandleAsync(request, subscriptionService);
            })
            .Produces<LifecycleResponse>()
            .WithTags("SubscriptionEndpoints");
    }

    public async Task<IResult> HandleAsync(LifecycleRequest request, ISubscriptionService subscriptionService)
    {
        Guard.Against.NullOrEmpty(request.Action, nameof(request.Action));

        var subscription = request.Action!.ToLowerInvariant() switch
        {
            "pause" => await subscriptionService.PauseAsync(request.SubscriptionId),
            "resume" => await subscriptionService.ResumeAsync(request.SubscriptionId),
            "reactivate" => await subscriptionService.ReactivateAsync(request.SubscriptionId),
            "cancel" => await subscriptionService.CancelAsync(request.SubscriptionId, ParseCancelTiming(request.CancelTiming), request.Reason),
            _ => throw new BillingProviderException($"Unknown lifecycle action '{request.Action}'. Expected pause, resume, cancel or reactivate.")
        };

        return Results.Ok(new LifecycleResponse(request.CorrelationId())
        {
            Subscription = SubscriptionDto.From(subscription)
        });
    }

    private static CancellationTiming ParseCancelTiming(string? timing)
        => string.Equals(timing, "EndOfPeriod", StringComparison.OrdinalIgnoreCase)
            ? CancellationTiming.EndOfPeriod
            : CancellationTiming.Immediate;
}

public class LifecycleRequest : BaseRequest
{
    public int SubscriptionId { get; set; }

    /// <summary>One of: pause, resume, cancel, reactivate.</summary>
    public string? Action { get; set; }

    /// <summary>For cancel: "Immediate" (default) or "EndOfPeriod".</summary>
    public string? CancelTiming { get; set; }

    public string? Reason { get; set; }
}

public class LifecycleResponse : BaseResponse
{
    public LifecycleResponse(Guid correlationId) : base(correlationId) { }
    public LifecycleResponse() { }

    public SubscriptionDto? Subscription { get; set; }
}
