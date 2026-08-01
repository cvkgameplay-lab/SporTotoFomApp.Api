using SporTotoFomApp.Api.Data;
using SporTotoFomApp.Api.Services;

namespace SporTotoFomApp.Api.Models;

public static class DtoMapper
{
    public static CurrentRoundDto ToDto(
        this CurrentRoundInfo round,
        IReadOnlyDictionary<int, string>? teamLogoUrls = null)
    {
        return new CurrentRoundDto(
            round.RoundId,
            round.RoundName,
            round.SeasonYear,
            round.WeekNumber,
            round.Matches
                .OrderBy(x => x.MatchOrder)
                .Select(x => new CurrentRoundMatchDto(
                    x.MatchOrder,
                    x.HomeTeamName,
                    x.AwayTeamName,
                    x.MatchDate,
                    x.TournamentId,
                    x.StageName,
                    x.LeagueRoundName,
                    GetLogoUrl(teamLogoUrls, x.HomeTeamProviderId),
                    GetLogoUrl(teamLogoUrls, x.AwayTeamProviderId)))
                .ToList());
    }

    public static HistoricalRefreshDto ToDto(this HistoricalRefreshResult result)
    {
        return new HistoricalRefreshDto(
            result.Success,
            result.Target,
            result.LineCount,
            result.PayoutCount,
            result.MatchCount);
    }

    public static PredictionRunEvaluationDto ToDto(this PredictionRunEvaluationSummary summary)
    {
        return new PredictionRunEvaluationDto(
            summary.RunId,
            summary.RoundId,
            summary.ActualResultLine,
            summary.BestHitCount,
            summary.AverageHitCount,
            summary.Hit15Count,
            summary.Hit14Count,
            summary.Hit13Count,
            summary.Hit12Count);
    }

    public static PredictionRunListItemDto ToDto(
        this PredictionRunListItem item,
        PredictionRunLiveSummary? liveSummary = null)
    {
        return new PredictionRunListItemDto(
            item.Id,
            item.TotalRequested,
            item.TotalGenerated,
            item.Notes,
            item.CreatedAt,
            item.RoundId,
            item.RoundName,
            item.BestHitCount,
            item.AverageHitCount,
            item.EvaluatedAt,
            liveSummary?.BestHitCount,
            liveSummary?.EvaluatedMatchCount ?? 0,
            liveSummary?.LeaderCount ?? 0);
    }

    public static PredictionRunDetailDto ToDto(
        this PredictionRunDetail detail,
        IReadOnlyDictionary<int, string>? teamLogoUrls = null,
        RoundLiveStatus? liveStatus = null)
    {
        var liveMatches = liveStatus?.Matches.ToDictionary(x => x.MatchOrder)
            ?? new Dictionary<int, RoundLiveMatch>();

        return new PredictionRunDetailDto(
            new PredictionRunHeaderDto(
                detail.Header.Id,
                detail.Header.TotalRequested,
                detail.Header.TotalGenerated,
                detail.Header.Notes,
                detail.Header.CreatedAt),
            detail.ModelInfo == null
                ? null
                : new PredictionRunModelInfoDto(
                    detail.ModelInfo.RoundId,
                    detail.ModelInfo.RoundName,
                    detail.ModelInfo.NesineProgramNo,
                    detail.ModelInfo.UsedNesinePopularity,
                    detail.ModelInfo.UsedHeadToHead,
                    detail.ModelInfo.UsedFeatureModel,
                    detail.ModelInfo.I15Min,
                    detail.ModelInfo.I15Max,
                    detail.ModelInfo.InitialTopCandidateLimit,
                    detail.ModelInfo.DiversePrePoolLimit,
                    detail.ModelInfo.ApiBudgetMultiplier,
                    detail.ModelInfo.ApiConcurrency,
                    detail.ModelInfo.MinHammingDistance,
                    detail.ModelInfo.MinHammingDistanceFinal,
                    detail.ModelInfo.MonteCarloScenarioCount,
                    detail.ModelInfo.ThirdChoiceMinRatio,
                    detail.ModelInfo.ProbabilityUniformBlend,
                    detail.ModelInfo.PatternScoreWeight,
                    detail.ModelInfo.WinnerPatternWeight,
                    detail.ModelInfo.RecentPatternWeight,
                    detail.ModelInfo.PreviousWeekPatternWeight,
                    detail.ModelInfo.SurpriseBalanceWeight,
                    detail.ModelInfo.CreatedAt),
            detail.Predictions
                .Select(x => new PredictionCouponDto(
                    x.Id,
                    x.ProfileName,
                    x.PredictionLine,
                    x.Utility,
                    x.P15Probability,
                    x.P14Probability,
                    x.P13Probability,
                    x.I15,
                    x.I14,
                    x.I13,
                    x.I12))
                .ToList(),
            detail.MatchMatrix
                .Select(x =>
                {
                    liveMatches.TryGetValue(x.MatchOrder, out var liveMatch);
                    var homeScore = liveMatch?.HomeScore ?? x.HomeScore;
                    var awayScore = liveMatch?.AwayScore ?? x.AwayScore;
                    var isFinal = liveMatch?.IsCompleted == true || detail.Evaluation != null;
                    var status = isFinal
                        ? "completed"
                        : liveMatch?.HasStarted == true ? "live" : "scheduled";

                    return new PredictionRunMatchMatrixDto(
                        x.MatchOrder,
                        x.HomeTeamName,
                        x.AwayTeamName,
                        x.P1,
                        x.PX,
                        x.P2,
                        x.K1,
                        x.KX,
                        x.K2,
                        homeScore,
                        awayScore,
                        GetLogoUrl(
                            teamLogoUrls,
                            liveMatch?.HomeTeamProviderId ?? x.HomeTeamProviderId),
                        GetLogoUrl(
                            teamLogoUrls,
                            liveMatch?.AwayTeamProviderId ?? x.AwayTeamProviderId),
                        liveMatch?.MatchDate,
                        status,
                        liveMatch?.ResultSymbol,
                        isFinal);
                })
                .ToList(),
            detail.Evaluation == null
                ? null
                : new PredictionRunResultDto(
                    detail.Evaluation.RoundId,
                    detail.Evaluation.ActualResultLine,
                    detail.Evaluation.BestHitCount,
                    detail.Evaluation.AverageHitCount,
                    detail.Evaluation.Hit15Count,
                    detail.Evaluation.Hit14Count,
                    detail.Evaluation.Hit13Count,
                    detail.Evaluation.Hit12Count,
                    detail.Evaluation.EvaluatedAt),
            liveStatus == null
                ? null
                : new PredictionRunLiveStatusDto(
                    liveStatus.RefreshedAt,
                    liveStatus.Matches.Count(x => x.IsCompleted),
                    liveStatus.Matches.Count(x => x.HasStarted && !x.IsCompleted),
                    liveStatus.Matches.Count(x => !x.HasStarted),
                    BuildCurrentResultLine(liveStatus.Matches)));
    }

    private static string BuildCurrentResultLine(IReadOnlyList<RoundLiveMatch> matches)
    {
        return string.Concat(matches
            .OrderBy(x => x.MatchOrder)
            .Select(x => string.IsNullOrWhiteSpace(x.ResultSymbol) ? "-" : x.ResultSymbol));
    }

    public static PredictionInsightDto ToDto(
        this CurrentPredictionInsight current,
        IReadOnlyDictionary<int, string>? teamLogoUrls = null)
    {
        return new PredictionInsightDto(
            current.CurrentRound.ToDto(teamLogoUrls),
            new PayoutInsightDto(
                current.Insight.Payout.RecommendedI15Min,
                current.Insight.Payout.RecommendedI15Max,
                current.Insight.Payout.SampleSize,
                current.Insight.Payout.Message),
            current.Insight.MatchInsights
                .OrderBy(x => x.MatchOrder)
                .Select(insight =>
                {
                    var match = current.CurrentRound.Matches.First(x => x.MatchOrder == insight.MatchOrder);
                    return new MatchInsightDto(
                        insight.MatchOrder,
                        match.HomeTeamName,
                        match.AwayTeamName,
                        GetLogoUrl(teamLogoUrls, match.HomeTeamProviderId),
                        GetLogoUrl(teamLogoUrls, match.AwayTeamProviderId),
                        new ProbabilityDto(
                            insight.Probabilities.One,
                            insight.Probabilities.Draw,
                            insight.Probabilities.Two),
                        insight.SampleSize,
                        insight.Count1,
                        insight.CountX,
                        insight.Count2,
                        insight.Components
                            .Select(x => new InsightComponentDto(
                                x.Name,
                                x.SampleSize,
                                x.Count1,
                                x.CountX,
                                x.Count2,
                                x.Weight))
                            .ToList(),
                        insight.Details
                            .Select(x => new InsightDetailDto(
                                x.RoundId,
                                x.RoundName,
                                x.MatchOrder,
                                x.MatchDate,
                                x.HomeTeamName,
                                x.AwayTeamName,
                                x.HomeScore,
                                x.AwayScore,
                                x.ResultSymbol))
                            .ToList());
                })
                .ToList());
    }

    private static string? GetLogoUrl(
        IReadOnlyDictionary<int, string>? teamLogoUrls,
        int? providerTeamId)
    {
        return providerTeamId != null &&
            teamLogoUrls != null &&
            teamLogoUrls.TryGetValue(providerTeamId.Value, out var logoUrl)
                ? logoUrl
                : null;
    }
}
