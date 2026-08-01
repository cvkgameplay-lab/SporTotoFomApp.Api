using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Models;
using SporTotoFomApp.Api.Services;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/rounds")]
public sealed class RoundsController : ControllerBase
{
    private readonly PredictionInsightQueryService _queryService;
    private readonly HistoricalResultsUpdateService _historicalResultsUpdateService;
    private readonly TeamLogoService _teamLogoService;
    private readonly ILogger<RoundsController> _logger;

    public RoundsController(
        PredictionInsightQueryService queryService,
        HistoricalResultsUpdateService historicalResultsUpdateService,
        TeamLogoService teamLogoService,
        ILogger<RoundsController> logger)
    {
        _queryService = queryService;
        _historicalResultsUpdateService = historicalResultsUpdateService;
        _teamLogoService = teamLogoService;
        _logger = logger;
    }

    [HttpGet("current")]
    public async Task<ActionResult<CurrentRoundDto>> GetCurrent(CancellationToken cancellationToken)
    {
        try
        {
            var round = await _queryService.GetCurrentRoundAsync(cancellationToken);
            if (round == null)
            {
                return NotFound();
            }

            var logoUrls = await ResolveLogoUrlsAsync(round.Matches, cancellationToken);
            return Ok(round.ToDto(logoUrls));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Current round could not be loaded.");
            return Problem("Guncel hafta bilgisi yuklenemedi.");
        }
    }

    [HttpGet("{roundId:int}/matches")]
    public async Task<ActionResult<RoundsMatchesResponseDto>> GetMatches(
        int roundId,
        CancellationToken cancellationToken)
    {
        try
        {
            var round = await _historicalResultsUpdateService.GetRoundForPredictionAsync(roundId, cancellationToken);
            if (round == null)
            {
                return NotFound();
            }

            var logoUrls = await ResolveLogoUrlsAsync(round.Matches, cancellationToken);
            var dto = round.ToDto(logoUrls);
            return Ok(new RoundsMatchesResponseDto(
                dto.RoundId,
                dto.RoundName,
                dto.Matches,
                SportotoProMaxText.Disclaimer));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Round {RoundId} matches could not be loaded.", roundId);
            return Problem("Hafta mac listesi yuklenemedi.");
        }
    }

    [HttpGet("{roundId:int}/probabilities")]
    public async Task<ActionResult<RoundProbabilitiesResponseDto>> GetProbabilities(
        int roundId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _queryService.GetInsightAsync(roundId, cancellationToken);
            if (result == null)
            {
                return NotFound();
            }

            var logoUrls = await ResolveLogoUrlsAsync(result.CurrentRound.Matches, cancellationToken);
            return Ok(ToProbabilitiesDto(result, logoUrls));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Round {RoundId} probabilities could not be built.", roundId);
            return Problem("Hafta olasilik analizi olusturulamadi.");
        }
    }

    private async Task<IReadOnlyDictionary<int, string>> ResolveLogoUrlsAsync(
        IReadOnlyList<CurrentRoundMatch> matches,
        CancellationToken cancellationToken)
    {
        return await _teamLogoService.ResolveAsync(
            matches.SelectMany(x => new[]
            {
                x.HomeTeamProviderId,
                x.AwayTeamProviderId
            }),
            cancellationToken);
    }

    private static RoundProbabilitiesResponseDto ToProbabilitiesDto(
        CurrentPredictionInsight result,
        IReadOnlyDictionary<int, string> logoUrls)
    {
        var matchesByOrder = result.CurrentRound.Matches.ToDictionary(x => x.MatchOrder);
        var rows = result.Insight.MatchInsights
            .OrderBy(x => x.MatchOrder)
            .Select(insight =>
            {
                var match = matchesByOrder[insight.MatchOrder];
                return new RoundMatchProbabilityDto(
                    insight.MatchOrder,
                    match.HomeTeamName,
                    match.AwayTeamName,
                    GetLogoUrl(logoUrls, match.HomeTeamProviderId),
                    GetLogoUrl(logoUrls, match.AwayTeamProviderId),
                    new ProbabilityDto(
                        insight.Probabilities.One,
                        insight.Probabilities.Draw,
                        insight.Probabilities.Two),
                    CalculateConfidence(insight.Probabilities),
                    insight.SampleSize,
                    insight.Components
                        .Select(x => new InsightComponentDto(
                            x.Name,
                            x.SampleSize,
                            x.Count1,
                            x.CountX,
                            x.Count2,
                            x.Weight))
                        .ToList());
            })
            .ToList();

        return new RoundProbabilitiesResponseDto(
            result.CurrentRound.RoundId,
            result.CurrentRound.RoundName,
            rows,
            SportotoProMaxText.Disclaimer);
    }

    private static double CalculateConfidence(SymbolProbabilities probabilities)
    {
        var values = new[] { probabilities.One, probabilities.Draw, probabilities.Two }
            .Select(x => Math.Clamp(x, 0.001, 1.0))
            .ToList();
        var sum = values.Sum();
        var normalized = values.Select(x => x / sum).ToList();
        var entropy = -normalized.Sum(x => x * Math.Log(x));
        var confidence = 1.0 - entropy / Math.Log(3.0);
        return Math.Round(Math.Clamp(confidence, 0.0, 1.0), 4);
    }

    private static string? GetLogoUrl(
        IReadOnlyDictionary<int, string> logoUrls,
        int? providerTeamId)
    {
        return providerTeamId != null && logoUrls.TryGetValue(providerTeamId.Value, out var logoUrl)
            ? logoUrl
            : null;
    }
}
