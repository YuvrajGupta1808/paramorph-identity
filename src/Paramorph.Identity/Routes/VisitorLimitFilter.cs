using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Paramorph.Identity.Models;
using Paramorph.Identity.Services;
using Paramorph.Identity.Utils;
using System.Globalization;

namespace Paramorph.Identity.Routes;

/// <summary>Counts a request under one of the limits for a visitor.</summary>
internal sealed class VisitorLimitFilter(VisitorLimit limit) : IEndpointFilter
{
    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        HttpContext httpContext = context.HttpContext;
        VisitorLimits limits = httpContext.RequestServices.GetRequiredService<VisitorLimits>();
        string visitorKey = VisitorAddressReader.ReadKey(httpContext.Connection.RemoteIpAddress);
        TimeSpan? retryAfter = limits.CountRequest(limit, visitorKey);
        if (retryAfter is null)
        {
            return await next(context);
        }

        httpContext.Response.Headers.RetryAfter =
            Math.Ceiling(retryAfter.Value.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        return ApiProblem.TooManyRequests();
    }
}
