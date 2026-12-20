using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WildTracker.Application.Interfaces;
using WildTracker.Contracts.Common;
using WildTracker.Contracts.DTOs;

namespace WildTracker.Api.Controllers;

[Route("api/stats")]
[Authorize]
public class StatsController : ApiControllerBase
{
    private readonly IStatsService _service;

    public StatsController(IStatsService service) => _service = service;

    [HttpGet("summary")]
    [ProducesResponseType(typeof(StatsSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StatsSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        var dto = await _service.GetSummaryAsync(cancellationToken);
        return Ok(dto with
        {
            Links =
            [
                MakeLink("self",       nameof(GetSummary),   "GET"),
                MakeLink("by-species", nameof(GetBySpecies), "GET"),
                MakeLink("by-month",   nameof(GetByMonth),   "GET"),
            ],
        });
    }

    [HttpGet("by-species")]
    [ProducesResponseType(typeof(CollectionResponse<SightingsBySpeciesDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<CollectionResponse<SightingsBySpeciesDto>>> GetBySpecies(CancellationToken cancellationToken)
    {
        var items = await _service.GetBySpeciesAsync(cancellationToken);
        return Ok(new CollectionResponse<SightingsBySpeciesDto>
        {
            Items = items,
            Links =
            [
                MakeLink("self",    nameof(GetBySpecies), "GET"),
                MakeLink("summary", nameof(GetSummary),   "GET"),
            ],
        });
    }

    [HttpGet("by-month")]
    [ProducesResponseType(typeof(CollectionResponse<SightingsByMonthDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<CollectionResponse<SightingsByMonthDto>>> GetByMonth(
        [FromQuery] int months = 12, CancellationToken cancellationToken = default)
    {
        var items = await _service.GetByMonthAsync(months, cancellationToken);
        return Ok(new CollectionResponse<SightingsByMonthDto>
        {
            Items = items,
            Links =
            [
                MakeLink("self",    nameof(GetByMonth),   "GET"),
                MakeLink("summary", nameof(GetSummary),   "GET"),
            ],
        });
    }
}
