using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Models;
using SporTotoFomApp.Api.Services;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/portfolio")]
public sealed class PortfolioController : ControllerBase
{
    private readonly PortfolioOptimizationService _portfolioOptimizationService;
    private readonly PredictionInsightQueryService _queryService;
    private readonly SubscriptionAccessService _subscriptionAccessService;
    private readonly ILogger<PortfolioController> _logger;

    public PortfolioController(
        PortfolioOptimizationService portfolioOptimizationService,
        PredictionInsightQueryService queryService,
        SubscriptionAccessService subscriptionAccessService,
        ILogger<PortfolioController> logger)
    {
        _portfolioOptimizationService = portfolioOptimizationService;
        _queryService = queryService;
        _subscriptionAccessService = subscriptionAccessService;
        _logger = logger;
    }

    [HttpPost("optimize")]
    public async Task<ActionResult<PortfolioOptimizeResponseDto>> Optimize(
        PortfolioOptimizeRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!_subscriptionAccessService.HasFeature(SubscriptionFeature.Portfolio))
            {
                return StatusCode(402, new
                {
                    message = "Portfoy optimizasyonu Premium veya Pro abonelik gerektirir.",
                    requiredTier = "Premium",
                    feature = SubscriptionFeature.Portfolio.ToString()
                });
            }

            var subscription = _subscriptionAccessService.GetCurrent();
            var enrichedRequest = request.Probabilities is { Count: > 0 }
                ? request
                : request with
                {
                    Probabilities = await TryLoadProbabilitiesAsync(request.RoundId, cancellationToken)
                };

            return Ok(_portfolioOptimizationService.Optimize(enrichedRequest, subscription));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Portfolio optimization failed for round {RoundId}.", request.RoundId);
            return Problem("Portfoy optimizasyonu tamamlanamadi.");
        }
    }

    private async Task<IReadOnlyList<MatchProbabilityInputDto>?> TryLoadProbabilitiesAsync(
        int roundId,
        CancellationToken cancellationToken)
    {
        try
        {
            var insight = await _queryService.GetInsightAsync(roundId, cancellationToken);
            return insight?.Insight.MatchInsights
                .Select(x => new MatchProbabilityInputDto(
                    x.MatchOrder,
                    x.Probabilities.One,
                    x.Probabilities.Draw,
                    x.Probabilities.Two))
                .ToList();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Probabilities could not be loaded for portfolio round {RoundId}.", roundId);
            return null;
        }
    }
}
