using SporTotoFomApp.Api.Data;

namespace SporTotoFomApp.Api.Services;

public sealed class PredictionInsightQueryService
{
    private readonly HistoricalResultsUpdateService _historicalResultsUpdateService;
    private readonly NesineProgramService _nesineProgramService;
    private readonly NesineProgramRepository _nesineProgramRepository;
    private readonly NesineHeadToHeadService _nesineHeadToHeadService;
    private readonly NesineHeadToHeadRepository _nesineHeadToHeadRepository;
    private readonly MatchModelFeatureRepository _matchModelFeatureRepository;
    private readonly PredictionInsightRepository _predictionInsightRepository;
    private readonly ILogger<PredictionInsightQueryService> _logger;

    public PredictionInsightQueryService(
        HistoricalResultsUpdateService historicalResultsUpdateService,
        NesineProgramService nesineProgramService,
        NesineProgramRepository nesineProgramRepository,
        NesineHeadToHeadService nesineHeadToHeadService,
        NesineHeadToHeadRepository nesineHeadToHeadRepository,
        MatchModelFeatureRepository matchModelFeatureRepository,
        PredictionInsightRepository predictionInsightRepository,
        ILogger<PredictionInsightQueryService> logger)
    {
        _historicalResultsUpdateService = historicalResultsUpdateService;
        _nesineProgramService = nesineProgramService;
        _nesineProgramRepository = nesineProgramRepository;
        _nesineHeadToHeadService = nesineHeadToHeadService;
        _nesineHeadToHeadRepository = nesineHeadToHeadRepository;
        _matchModelFeatureRepository = matchModelFeatureRepository;
        _predictionInsightRepository = predictionInsightRepository;
        _logger = logger;
    }

    public Task<CurrentRoundInfo?> GetCurrentRoundAsync(CancellationToken cancellationToken)
    {
        return _historicalResultsUpdateService.GetLatestRoundForPredictionAsync(cancellationToken);
    }

    public async Task<CurrentPredictionInsight?> GetCurrentInsightAsync(CancellationToken cancellationToken)
    {
        var currentRound = await GetCurrentRoundAsync(cancellationToken);
        if (currentRound == null)
        {
            return null;
        }

        return await BuildInsightAsync(currentRound, true, cancellationToken);
    }

    public async Task<CurrentPredictionInsight?> GetInsightAsync(
        int roundId,
        CancellationToken cancellationToken)
    {
        var round = await _historicalResultsUpdateService.GetRoundForPredictionAsync(roundId, cancellationToken);
        if (round == null)
        {
            return null;
        }

        return await BuildInsightAsync(round, false, cancellationToken);
    }

    private async Task<CurrentPredictionInsight> BuildInsightAsync(
        CurrentRoundInfo currentRound,
        bool refreshExternalSnapshots,
        CancellationToken cancellationToken)
    {
        NesineProgram? program = null;
        IReadOnlyDictionary<int, NesineHeadToHeadSummary>? headToHeadByMatchNo = null;
        IReadOnlyDictionary<int, MatchModelFeature>? featuresByMatchNo = null;

        if (refreshExternalSnapshots)
        {
            try
            {
                program = await _nesineProgramService.GetProgramAsync(cancellationToken);
                if (program != null)
                {
                    await _nesineProgramRepository.SaveSnapshotAsync(currentRound, program, cancellationToken);
                    headToHeadByMatchNo = await LoadAndSaveHeadToHeadAsync(currentRound, program, cancellationToken);

                    await _matchModelFeatureRepository.BuildAndSaveAsync(currentRound.RoundId, cancellationToken);
                    featuresByMatchNo = _matchModelFeatureRepository.LoadForRound(currentRound.RoundId);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Nesine/model snapshot refresh failed; building DB-only insight.");
            }
        }
        else
        {
            try
            {
                featuresByMatchNo = _matchModelFeatureRepository.LoadForRound(currentRound.RoundId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Stored model features could not be loaded for round {RoundId}.", currentRound.RoundId);
            }
        }

        var insight = _predictionInsightRepository.Build(
            currentRound,
            program?.Matches,
            headToHeadByMatchNo,
            featuresByMatchNo);

        return new CurrentPredictionInsight(currentRound, insight);
    }

    private async Task<IReadOnlyDictionary<int, NesineHeadToHeadSummary>> LoadAndSaveHeadToHeadAsync(
        CurrentRoundInfo currentRound,
        NesineProgram program,
        CancellationToken cancellationToken)
    {
        var summaries = new Dictionary<int, NesineHeadToHeadSummary>();
        var extras = new Dictionary<int, IReadOnlyList<NesineHeadToHeadExtraSnapshot>>();

        foreach (var match in program.Matches.Values.OrderBy(x => x.MatchNo))
        {
            var summary = await _nesineHeadToHeadService.GetSummaryAsync(match.BahisKod, cancellationToken);
            if (summary != null)
            {
                summaries[match.MatchNo] = summary;
            }

            var extraSnapshots = await _nesineHeadToHeadService.GetExtraSnapshotsAsync(match.BahisKod, cancellationToken);
            if (extraSnapshots.Count > 0)
            {
                extras[match.MatchNo] = extraSnapshots;
            }
        }

        await _nesineHeadToHeadRepository.SaveSnapshotsAsync(
            currentRound,
            program,
            summaries,
            extras,
            cancellationToken);

        return summaries;
    }
}

public sealed record CurrentPredictionInsight(CurrentRoundInfo CurrentRound, PredictionInsight Insight);
