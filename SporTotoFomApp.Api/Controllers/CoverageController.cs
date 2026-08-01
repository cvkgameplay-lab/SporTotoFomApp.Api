using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Models;
using SporTotoFomApp.Api.Services;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/coverage")]
public sealed class CoverageController : ControllerBase
{
    private readonly CoverageGenerationService _coverageGenerationService;
    private readonly PredictionInsightQueryService _queryService;
    private readonly SubscriptionAccessService _subscriptionAccessService;
    private readonly ILogger<CoverageController> _logger;

    public CoverageController(
        CoverageGenerationService coverageGenerationService,
        PredictionInsightQueryService queryService,
        SubscriptionAccessService subscriptionAccessService,
        ILogger<CoverageController> logger)
    {
        _coverageGenerationService = coverageGenerationService;
        _queryService = queryService;
        _subscriptionAccessService = subscriptionAccessService;
        _logger = logger;
    }

    [HttpPost("generate")]
    public async Task<ActionResult<CoverageGenerateResponseDto>> Generate(
        CoverageGenerateRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var subscription = _subscriptionAccessService.GetCurrent();
            var target = request.CoverageTarget?.Trim().ToLowerInvariant();
            var requiredFeature = target is "14" or "coverage14"
                ? SubscriptionFeature.Coverage14
                : SubscriptionFeature.Coverage13;
            if (!_subscriptionAccessService.HasFeature(requiredFeature))
            {
                return StatusCode(402, new
                {
                    message = "Kapsama uretimi Premium veya Pro abonelik gerektirir.",
                    requiredTier = "Premium",
                    feature = requiredFeature.ToString()
                });
            }

            var enrichedRequest = request.Probabilities is { Count: > 0 }
                ? request
                : request with
                {
                    Probabilities = await TryLoadProbabilitiesAsync(request.RoundId, cancellationToken)
                };

            return Ok(_coverageGenerationService.Generate(enrichedRequest, subscription));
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
            _logger.LogError(ex, "Coverage generation failed for round {RoundId}.", request.RoundId);
            return Problem("Kapsama analizi olusturulamadi.");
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
            _logger.LogWarning(ex, "Probabilities could not be loaded for coverage round {RoundId}.", roundId);
            return null;
        }
    }
}
