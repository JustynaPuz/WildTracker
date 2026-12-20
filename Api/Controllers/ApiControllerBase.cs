using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using WildTracker.Application.Exceptions;
using WildTracker.Contracts.Common;

namespace WildTracker.Api.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
            ? id
            : throw new UnauthorizedException("User not authenticated.");

    /// <summary>self / first / last, plus prev / next when they exist; <paramref name="pageLink"/> builds the link for a given rel and page.</summary>
    protected static IReadOnlyList<Link> BuildPaginationLinks(int page, int totalPages, Func<string, int, Link> pageLink)
    {
        var links = new List<Link>
        {
            pageLink("self",  page),
            pageLink("first", 1),
            pageLink("last",  Math.Max(totalPages, 1)),
        };
        if (page > 1)          links.Add(pageLink("prev", page - 1));
        if (page < totalPages) links.Add(pageLink("next", page + 1));
        return links;
    }

    protected Link MakeLink(string rel, string action, string method, object? values = null) =>
        new(rel, Url.ActionLink(action, values: values)!, method);

    protected Link MakeLink(string rel, string action, string controller, string method, object? values = null) =>
        new(rel, Url.ActionLink(action, controller, values)!, method);
}
