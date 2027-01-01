using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Routes;

/// <summary>Refuses a request that changes something unless it comes from the app itself.</summary>
internal sealed class RequestTrustFilter(IAntiforgery antiforgery, IdentitySettings settings) : IEndpointFilter
{
    private readonly string _appOrigin = settings.AppUrl.GetLeftPart(UriPartial.Authority);

    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        HttpRequest request = context.HttpContext.Request;
        if (HttpMethods.IsGet(request.Method))
        {
            return await next(context);
        }

        // The framework's own switch lets JSON and DELETE requests through without a token, so this asks for it.
        bool isTrusted = request.Headers.Origin == _appOrigin
            && await antiforgery.IsRequestValidAsync(context.HttpContext);
        return isTrusted ? await next(context) : ApiProblem.RequestNotTrusted();
    }
}
