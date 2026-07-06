using System;
using System.Threading.Tasks;
using Ardalis.GuardClauses;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;
using MinimalApi.Endpoint;

namespace Microsoft.eShopWeb.PublicApi.SubscriptionEndpoints;

/// <summary>
/// Previews and commits a plan change (UC3). The preview endpoint returns the prorated (or
/// next-renewal) cost; the commit endpoint re-verifies the confirmed preview and rejects a stale one.
/// </summary>
public class PlanChangeEndpoint : IEndpoint<IResult, PlanChangeRequest, ISubscriptionService>
{
    public void AddRoute(IEndpointRouteBuilder app)
    {
        app.MapPost("api/subscriptions/{subscriptionId}/plan-change/preview",
            [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)] async
            (int subscriptionId, PlanChangeRequest request, ISubscriptionService subscriptionService) =>
            {
                request.SubscriptionId = subscriptionId;
                return await PreviewAsync(request, subscriptionService);
            })
            .Produces<PlanChangePreviewResponse>()
            .WithTags("SubscriptionEndpoints");

        app.MapPost("api/subscriptions/{subscriptionId}/plan-change",
            [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)] async
            (int subscriptionId, PlanChangeRequest request, ISubscriptionService subscriptionService) =>
            {
                request.SubscriptionId = subscriptionId;
                return await HandleAsync(request, subscriptionService);
            })
            .Produces<PlanChangeResponse>()
            .WithTags("SubscriptionEndpoints");
    }

    public async Task<IResult> PreviewAsync(PlanChangeRequest request, ISubscriptionService subscriptionService)
    {
        Guard.Against.NullOrEmpty(request.TargetPlanHandle, nameof(request.TargetPlanHandle));

        var timing = ParseTiming(request.Timing);
        var preview = await subscriptionService.PreviewPlanChangeAsync(request.SubscriptionId, request.TargetPlanHandle!, timing);
        return Results.Ok(new PlanChangePreviewResponse(request.CorrelationId())
        {
            Preview = PlanChangePreviewDto.From(preview)
        });
    }

    public async Task<IResult> HandleAsync(PlanChangeRequest request, ISubscriptionService subscriptionService)
    {
        Guard.Against.NullOrEmpty(request.TargetPlanHandle, nameof(request.TargetPlanHandle));

        var timing = ParseTiming(request.Timing);

        // The client echoes back the previewed signature; the service rejects a stale one (UC3).
        var subscription = await subscriptionService.ChangePlanAsync(
            request.SubscriptionId, request.TargetPlanHandle!, timing, request.ConfirmedSignature);
        return Results.Ok(new PlanChangeResponse(request.CorrelationId())
        {
            Subscription = SubscriptionDto.From(subscription)
        });
    }

    private static PlanChangeTiming ParseTiming(string? timing)
        => string.Equals(timing, "NextRenewal", StringComparison.OrdinalIgnoreCase)
            ? PlanChangeTiming.NextRenewal
            : PlanChangeTiming.Immediate;
}

public class PlanChangeRequest : BaseRequest
{
    public int SubscriptionId { get; set; }
    public string? TargetPlanHandle { get; set; }

    /// <summary>"Immediate" (default) or "NextRenewal".</summary>
    public string? Timing { get; set; }

    /// <summary>Optional preview signature to guard against a stale preview at commit time.</summary>
    public string? ConfirmedSignature { get; set; }
}

public class PlanChangePreviewResponse : BaseResponse
{
    public PlanChangePreviewResponse(Guid correlationId) : base(correlationId) { }
    public PlanChangePreviewResponse() { }

    public PlanChangePreviewDto? Preview { get; set; }
}

public class PlanChangeResponse : BaseResponse
{
    public PlanChangeResponse(Guid correlationId) : base(correlationId) { }
    public PlanChangeResponse() { }

    public SubscriptionDto? Subscription { get; set; }
}
