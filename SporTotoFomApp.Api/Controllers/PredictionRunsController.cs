using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Data;
using SporTotoFomApp.Api.Models;
using SporTotoFomApp.Api.Services;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/prediction-runs")]
public sealed class PredictionRunsController : ControllerBase
{
    private readonly PredictionRepository _predictionRepository;
    private readonly TeamLogoService _teamLogoService;
    private readonly HistoricalResultsUpdateService _historicalResultsUpdateService;
    private readonly NesineResultService _nesineResultService;
    private readonly ILogger<PredictionRunsController> _logger;

    public PredictionRunsController(
        PredictionRepository predictionRepository,
        TeamLogoService teamLogoService,
        HistoricalResultsUpdateService historicalResultsUpdateService,
        NesineResultService nesineResultService,
        ILogger<PredictionRunsController> logger)
    {
        _predictionRepository = predictionRepository;
        _teamLogoService = teamLogoService;
        _historicalResultsUpdateService = historicalResultsUpdateService;
        _nesineResultService = nesineResultService;
        _logger = logger;
    }

    [HttpPost("evaluate")]
    public async Task<ActionResult<IReadOnlyList<PredictionRunEvaluationDto>>> Evaluate(CancellationToken cancellationToken)
    {
        try
        {
            var result = await _predictionRepository.EvaluatePendingRunsAsync(cancellationToken);
            return Ok(result.Select(x => x.ToDto()).ToList());
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Prediction run evaluation failed.");
            return Problem("Tahmin run degerlendirme islemi tamamlanamadi.");
        }
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PredictionRunListItemDto>>> GetRecent(
        [FromQuery] int take = 25,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _predictionRepository.GetRecentRunsAsync(take, cancellationToken);
            var liveCandidateRuns = result
                .Where(x => x.EvaluatedAt == null && x.RoundId.HasValue)
                .ToList();
            var predictionLines = await _predictionRepository.GetPredictionLinesAsync(
                liveCandidateRuns.Select(x => x.Id),
                cancellationToken);
            var liveStatuses = new Dictionary<(int RoundId, int? ProgramNo), RoundLiveStatus?>();

            foreach (var group in liveCandidateRuns
                .GroupBy(x => (
                    RoundId: x.RoundId!.Value,
                    ProgramNo: x.NesineProgramNo)))
            {
                var sportTotoTask = _historicalResultsUpdateService.GetRoundLiveStatusAsync(
                    group.Key.RoundId,
                    cancellationToken);
                var nesineTask = group.Key.ProgramNo is int programNo
                    ? _nesineResultService.GetProgramResultAsync(programNo, cancellationToken)
                    : Task.FromResult<NesineProgramResult?>(null);

                await Task.WhenAll(sportTotoTask, nesineTask);
                liveStatuses[group.Key] = PredictionLiveStatusMerger.Merge(
                    group.Key.RoundId,
                    await sportTotoTask,
                    await nesineTask);
            }

            return Ok(result.Select(run =>
            {
                liveStatuses.TryGetValue(
                    (run.RoundId ?? 0, run.NesineProgramNo),
                    out var liveStatus);
                predictionLines.TryGetValue(run.Id, out var lines);
                var liveSummary = PredictionRunLiveCalculator.Calculate(
                    lines ?? [],
                    liveStatus);

                return run.ToDto(liveSummary);
            }).ToList());
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Prediction runs could not be listed.");
            return Problem("Tahmin run listesi okunamadi.");
        }
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PredictionRunDetailDto>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _predictionRepository.GetRunAsync(id, cancellationToken);
            if (result == null)
            {
                return NotFound();
            }

            RoundLiveStatus? liveStatus = null;
            if (result.ModelInfo?.RoundId is int roundId)
            {
                var sportTotoTask = _historicalResultsUpdateService.GetRoundLiveStatusAsync(
                    roundId,
                    cancellationToken);
                var nesineTask = result.ModelInfo.NesineProgramNo is int programNo
                    ? _nesineResultService.GetProgramResultAsync(programNo, cancellationToken)
                    : Task.FromResult<NesineProgramResult?>(null);

                await Task.WhenAll(sportTotoTask, nesineTask);
                liveStatus = PredictionLiveStatusMerger.Merge(
                    roundId,
                    await sportTotoTask,
                    await nesineTask);
            }

            var logoIds = result.MatchMatrix.SelectMany(x => new[]
                {
                    x.HomeTeamProviderId,
                    x.AwayTeamProviderId
                })
                .Concat(liveStatus?.Matches.SelectMany(x => new[]
                {
                    x.HomeTeamProviderId,
                    x.AwayTeamProviderId
                }) ?? []);
            var logoUrls = await _teamLogoService.ResolveAsync(logoIds, cancellationToken);

            return Ok(result.ToDto(logoUrls, liveStatus));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Prediction run {RunId} could not be loaded.", id);
            return Problem("Tahmin run detayi okunamadi.");
        }
    }
}
