using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using StrictId;

namespace SharedKernel.Endpoint;

/// <summary>
/// Route constraint for StrictId ids: <c>{id:strictid}</c>. Accepts what <see cref="Id"/> can
/// parse — the ULID form the API returns in JSON (<c>01JF…</c>) and a GUID. Use it instead of
/// <c>{id:guid}</c>, which rejects the ULID the client sends back and turns every call into a 404.
/// A value that doesn't parse doesn't match the route, so the response is 404.
/// </summary>
public sealed class StrictIdRouteConstraint : IRouteConstraint
{
    public const string Name = "strictid";

    public bool Match(
        HttpContext? httpContext,
        IRouter? route,
        string routeKey,
        RouteValueDictionary values,
        RouteDirection routeDirection
    )
    {
        if (!values.TryGetValue(routeKey, out var raw) || raw is null)
        {
            return false;
        }

        var text = Convert.ToString(raw, CultureInfo.InvariantCulture);

        return Id.TryParse(text, CultureInfo.InvariantCulture, out _);
    }
}
