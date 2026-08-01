using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Models;
using SporTotoFomApp.Api.Services;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/current-round")]
public sealed class CurrentRoundController : ControllerBase
{
    private readonly PredictionInsightQueryService _queryService;
    private readonly TeamLogoService _teamLogoService;
    private readonly ILogger<CurrentRoundController> _logger;

    public CurrentRoundController(
        PredictionInsightQueryService queryService,
        TeamLogoService teamLogoService,
        ILogger<CurrentRoundController> logger)
    {
        _queryService = queryService;
        _teamLogoService = teamLogoService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<CurrentRoundDto>> Get(CancellationToken cancellationToken)
    {
        try
        {
            var round = await _queryService.GetCurrentRoundAsync(cancellationToken);
            if (round == null)
            {
                return NotFound();
            }

            var logoUrls = await _teamLogoService.ResolveAsync(
                round.Matches.SelectMany(x => new[]
                {
                    x.HomeTeamProviderId,
                    x.AwayTeamProviderId
                }),
                cancellationToken);

            return Ok(round.ToDto(logoUrls));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Current round could not be loaded.");
            return Problem("Guncel tahmin haftasi yuklenemedi.");
        }
    }
}
