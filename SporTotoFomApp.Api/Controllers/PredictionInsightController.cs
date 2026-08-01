using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Models;
using SporTotoFomApp.Api.Services;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/prediction-insight")]
public sealed class PredictionInsightController : ControllerBase
{
    private readonly PredictionInsightQueryService _queryService;
    private readonly TeamLogoService _teamLogoService;
    private readonly ILogger<PredictionInsightController> _logger;

    public PredictionInsightController(
        PredictionInsightQueryService queryService,
        TeamLogoService teamLogoService,
        ILogger<PredictionInsightController> logger)
    {
        _queryService = queryService;
        _teamLogoService = teamLogoService;
        _logger = logger;
    }

    [HttpGet("current")]
    public async Task<ActionResult<PredictionInsightDto>> GetCurrent(CancellationToken cancellationToken)
    {
        try
        {
            var result = await _queryService.GetCurrentInsightAsync(cancellationToken);
            if (result == null)
            {
                return NotFound();
            }

            var logoUrls = await _teamLogoService.ResolveAsync(
                result.CurrentRound.Matches.SelectMany(x => new[]
                {
                    x.HomeTeamProviderId,
                    x.AwayTeamProviderId
                }),
                cancellationToken);

            return Ok(result.ToDto(logoUrls));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Current prediction insight could not be built.");
            return Problem("Guncel tahmin insight verisi olusturulamadi.");
        }
    }
}
