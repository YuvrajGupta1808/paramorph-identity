using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Paramorph.Identity.Models;
using Paramorph.Identity.Routes;

namespace Paramorph.Identity;

/// <summary>Puts sign-in into the requests of a server.</summary>
public static class IdentityPipeline
{
    private const string ApiPath = "/api";
    private const int MaxBodyBytes = 16 * 1024;

    /// <summary>Adds the routes of sign-in, under <c>/api</c>.</summary>
    /// <param name="server">The server.</param>
    /// <returns>The same server.</returns>
    public static IEndpointRouteBuilder MapParamorphIdentity(this IEndpointRouteBuilder server)
    {
        RouteGroupBuilder api = server.MapGroup(ApiPath)
            .RequireCors(IdentityServices.AppOriginPolicy)
            .WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes))
            .AddEndpointFilter(new VisitorLimitFilter(VisitorLimit.AnyRequest))
            .AddEndpointFilter<RouteGroupBuilder, RequestTrustFilter>();
        AccountRoutes.Map(api);
        SessionRoutes.Map(api);
        return server;
    }

    /// <summary>Adds the steps that every request goes through. It comes after the server's own proxy settings.</summary>
    /// <param name="server">The server.</param>
    /// <returns>The same server.</returns>
    public static IApplicationBuilder UseParamorphIdentity(this IApplicationBuilder server) =>

        // The order matters: errors of all later steps are caught, and a preflight request needs no sign-in.
        server.UseExceptionHandler()
            .UseCors()
            .UseAuthentication()
            .UseAuthorization();
}
