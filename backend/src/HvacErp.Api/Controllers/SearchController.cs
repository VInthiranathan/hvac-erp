using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;

namespace HvacErp.Api.Controllers;

/// <summary>The toolbar's global search (<c>/api/search</c>), readable by any signed-in user.</summary>
[ApiController]
[Authorize]
[Route("api/search")]
public class SearchController(ISearchService search) : ControllerBase
{
    /// <summary>
    /// Clients (name, code, phone, mobile, tax code), quotes (number, as <c>12</c>, <c>12/1</c> or
    /// <c>12/1.2</c>) and repairs (id, description) matching <paramref name="q"/>, at most
    /// <paramref name="limit"/> of each (1–10, default 5), each group saying whether there are more.
    /// Text needs two characters; a shorter term finds only numbers.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<GlobalSearchDto>> Get([FromQuery] string? q, [FromQuery] int limit = 5, CancellationToken cancellationToken = default) =>
        Ok(await search.SearchAsync(q, limit, cancellationToken));
}
