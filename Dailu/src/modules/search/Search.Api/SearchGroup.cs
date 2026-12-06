using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Search.Api.Endpoints.Search;
using SharedKernel.Endpoint;

namespace Search.Api;

public sealed class SearchGroup : IEndpointGroup
{
    public void MapGroupEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/search").WithTags("Search");

        group.MapSearchEndpoint(); // GET /search?q=...&types=...&take=...
    }
}
