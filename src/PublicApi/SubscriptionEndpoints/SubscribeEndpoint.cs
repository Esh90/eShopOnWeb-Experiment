using System.Security.Claims;
using System.Threading.Tasks;
using Ardalis.GuardClauses;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;
using MinimalApi.Endpoint;

namespace Microsoft.eShopWeb.PublicApi.SubscriptionEndpoints;

/// <summary>
/// Enrolls the authenticated user in a plan (UC1). The user reference is the JWT identity name
/// (§4.4), so enrollment is idempotent on that reference.
/// </summary>
public class SubscribeEndpoint : IEndpoint<IResult, SubscribeRequest, ISubscriptionService>
{
    public void AddRoute(IEndpointRouteBuilder app)
    {
        app.MapPost("api/subscriptions",
            [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)] async
            (SubscribeRequest request, ClaimsPrincipal user, ISubscriptionService subscriptionService) =>
            {
                request.UserReference = user.Identity?.Name;
                return await HandleAsync(request, subscriptionService);
            })
            .Produces<SubscribeResponse>()
            .WithTags("SubscriptionEndpoints");
    }

    public async Task<IResult> HandleAsync(SubscribeRequest request, ISubscriptionService subscriptionService)
    {
        Guard.Against.NullOrEmpty(request.UserReference, nameof(request.UserReference));
        Guard.Against.NullOrEmpty(request.PlanHandle, nameof(request.PlanHandle));

        var subscription = await subscriptionService.SubscribeAsync(
            request.UserReference!, request.UserReference!, request.PlanHandle!);

        return Results.Ok(new SubscribeResponse(request.CorrelationId())
        {
            Subscription = SubscriptionDto.From(subscription)
        });
    }
}

public class SubscribeRequest : BaseRequest
{
    public string? PlanHandle { get; set; }

    /// <summary>Set by the endpoint from the authenticated identity; not client-supplied.</summary>
    public string? UserReference { get; set; }
}

public class SubscribeResponse : BaseResponse
{
    public SubscribeResponse(System.Guid correlationId) : base(correlationId) { }
    public SubscribeResponse() { }

    public SubscriptionDto? Subscription { get; set; }
}
