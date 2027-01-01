using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Paramorph.Identity.Models;
using Paramorph.Identity.Repositories;
using Paramorph.Identity.Routes;

namespace Paramorph.Identity;

/// <summary>Puts sign-in into the requests of a server, and keeps its tables up to date.</summary>
public static class IdentityPipeline
{
    private const string ApiPath = "/api";
    private const int MaxBodyBytes = 16 * 1024;

    /// <summary>Changes the tables to what this version needs. It runs before a new version starts.</summary>
    /// <param name="migrationsConnection">The connection of the database user that may change tables.</param>
    /// <param name="cancellationToken">Ends the wait for the database.</param>
    /// <returns>A task that ends once the tables are up to date.</returns>
    public static async Task MigrateAsync(string migrationsConnection, CancellationToken cancellationToken)
    {
        DbContextOptionsBuilder<AccountDbContext> options = new();
        DatabaseConnector.Connect(options, migrationsConnection);
        await using AccountDbContext context = new(options.Options);
        await context.Database.MigrateAsync(cancellationToken);
    }

    /// <summary>Adds the routes of sign-in, under <c>/api</c>.</summary>
    /// <param name="server">The server.</param>
    /// <returns>The same server.</returns>
    public static IEndpointRouteBuilder MapParamorphIdentity(this IEndpointRouteBuilder server)
    {
        RouteGroupBuilder api = AddRequestRules(server.MapGroup(ApiPath));
        AccountRoutes.Map(api);
        ExternalSignInRoutes.Map(api);
        SessionRoutes.Map(api);

        // First in the line, so that it also reshapes what the other rules refuse.
        SmallWindow closingPage = new();
        RouteGroupBuilder smallWindow = AddRequestRules(
            server.MapGroup(ApiPath).WithMetadata(closingPage).AddEndpointFilter(closingPage));
        ExternalSignInRoutes.MapSmallWindow(smallWindow);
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

    private static RouteGroupBuilder AddRequestRules(RouteGroupBuilder routes) => routes
        .RequireCors(IdentityServices.AppOriginPolicy)
        .WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes))
        .AddEndpointFilter(new VisitorLimitFilter(VisitorLimit.AnyRequest))
        .AddEndpointFilter<RouteGroupBuilder, RequestTrustFilter>();
}
