namespace SporTotoFomApp.Api.Models;

public sealed record CurrentRoundDto(
    int RoundId,
    string RoundName,
    int? SeasonYear,
    int? WeekNumber,
    IReadOnlyList<CurrentRoundMatchDto> Matches);

public sealed record CurrentRoundMatchDto(
    int MatchOrder,
    string HomeTeamName,
    string AwayTeamName,
    DateTime? MatchDate,
    int? TournamentId,
    string? StageName,
    string? LeagueRoundName,
    string? HomeTeamLogoUrl,
    string? AwayTeamLogoUrl);

public sealed record HistoricalRefreshDto(
    bool Success,
    string Target,
    int LineCount,
    int PayoutCount,
    int MatchCount);

public sealed record PredictionRunEvaluationDto(
    int RunId,
    int RoundId,
    string ActualResultLine,
    int BestHitCount,
    double AverageHitCount,
    int Hit15Count,
    int Hit14Count,
    int Hit13Count,
    int Hit12Count);

public sealed record PredictionRunListItemDto(
    int Id,
    int TotalRequested,
    int TotalGenerated,
    string? Notes,
    DateTime CreatedAt,
    int? RoundId,
    string? RoundName,
    int? BestHitCount,
    double? AverageHitCount,
    DateTime? EvaluatedAt,
    int? LiveBestHitCount,
    int LiveEvaluatedMatchCount,
    int LiveLeaderCount);

public sealed record PredictionRunDetailDto(
    PredictionRunHeaderDto Header,
    PredictionRunModelInfoDto? ModelInfo,
    IReadOnlyList<PredictionCouponDto> Predictions,
    IReadOnlyList<PredictionRunMatchMatrixDto> MatchMatrix,
    PredictionRunResultDto? Result,
    PredictionRunLiveStatusDto? LiveStatus);

public sealed record PredictionRunHeaderDto(
    int Id,
    int TotalRequested,
    int TotalGenerated,
    string? Notes,
    DateTime CreatedAt);

public sealed record PredictionRunModelInfoDto(
    int? RoundId,
    string? RoundName,
    int? NesineProgramNo,
    bool UsedNesinePopularity,
    bool UsedHeadToHead,
    bool UsedFeatureModel,
    int I15Min,
    int I15Max,
    int InitialTopCandidateLimit,
    int DiversePrePoolLimit,
    int ApiBudgetMultiplier,
    int ApiConcurrency,
    int MinHammingDistance,
    int MinHammingDistanceFinal,
    int MonteCarloScenarioCount,
    double ThirdChoiceMinRatio,
    double ProbabilityUniformBlend,
    double PatternScoreWeight,
    double WinnerPatternWeight,
    double RecentPatternWeight,
    double PreviousWeekPatternWeight,
    double SurpriseBalanceWeight,
    DateTime CreatedAt);

public sealed record PredictionCouponDto(
    int Id,
    string? ProfileName,
    string PredictionLine,
    double Utility,
    double P15Probability,
    double P14Probability,
    double P13Probability,
    int I15,
    int I14,
    int I13,
    int I12);

public sealed record PredictionRunMatchMatrixDto(
    int MatchOrder,
    string? HomeTeamName,
    string? AwayTeamName,
    double? P1,
    double? PX,
    double? P2,
    int K1,
    int KX,
    int K2,
    int? HomeScore,
    int? AwayScore,
    string? HomeTeamLogoUrl,
    string? AwayTeamLogoUrl,
    DateTime? MatchDate,
    string MatchStatus,
    string? CurrentResult,
    bool IsResultFinal);

public sealed record PredictionRunLiveStatusDto(
    DateTimeOffset RefreshedAt,
    int CompletedMatchCount,
    int InProgressMatchCount,
    int NotStartedMatchCount,
    string CurrentResultLine);

public sealed record PredictionRunResultDto(
    int RoundId,
    string ActualResultLine,
    int BestHitCount,
    double AverageHitCount,
    int Hit15Count,
    int Hit14Count,
    int Hit13Count,
    int Hit12Count,
    DateTime EvaluatedAt);

public sealed record PredictionInsightDto(
    CurrentRoundDto CurrentRound,
    PayoutInsightDto Payout,
    IReadOnlyList<MatchInsightDto> Matches);

public sealed record PayoutInsightDto(
    int RecommendedI15Min,
    int RecommendedI15Max,
    int SampleSize,
    string Message);

public sealed record MatchInsightDto(
    int MatchOrder,
    string HomeTeamName,
    string AwayTeamName,
    string? HomeTeamLogoUrl,
    string? AwayTeamLogoUrl,
    ProbabilityDto Probabilities,
    int SampleSize,
    int Count1,
    int CountX,
    int Count2,
    IReadOnlyList<InsightComponentDto> Components,
    IReadOnlyList<InsightDetailDto> Details);

public sealed record ProbabilityDto(double One, double Draw, double Two);

public sealed record InsightComponentDto(
    string Name,
    int SampleSize,
    int Count1,
    int CountX,
    int Count2,
    double Weight);

public sealed record InsightDetailDto(
    int? RoundId,
    string? RoundName,
    int MatchOrder,
    DateTime? MatchDate,
    string? HomeTeamName,
    string? AwayTeamName,
    int? HomeScore,
    int? AwayScore,
    string ResultSymbol);

public sealed record ExperimentStartRequestDto(
    int? DesiredCouponCount,
    int? MaxIterations,
    Dictionary<string, string>? Parameters);

public sealed record ExperimentStartResponseDto(
    string Status,
    string Message,
    ExperimentStartRequestDto Request);

public sealed record AutopsyRoundsResponseDto(
    IReadOnlyList<AutopsyRoundDto> Rounds,
    IReadOnlyList<string> Warnings);

public sealed record AutopsyRoundDto(
    int RoundId,
    string? RoundName,
    string? ActualResultLine,
    int? SourceRunId,
    int ExactCount,
    int Hit14PlusCount,
    int PositiveRoiCount,
    int AttemptCount,
    DateTime? LastEvaluatedAt);

public sealed record AutopsySummaryResponseDto(
    int TotalAttempts,
    int Exact15Count,
    int Hit14PlusCount,
    int PositiveRoiCount,
    IReadOnlyList<AutopsyRoundSummaryDto> BestRounds,
    IReadOnlyList<AutopsyParameterSummaryDto> BestParameters,
    IReadOnlyList<string> Warnings);

public sealed record AutopsyRoundSummaryDto(
    int RoundId,
    string? RoundName,
    int AttemptCount,
    int Exact15Count,
    int Hit14PlusCount,
    int PositiveRoiCount,
    int BestCorrectCount,
    decimal BestNetProfit,
    double BestRoi);

public sealed record AutopsyParameterSummaryDto(
    decimal? ThirdSelectionThreshold,
    decimal? ThirdChoiceMinRatio,
    decimal? UniformBlend,
    decimal? ProbabilitySmoothing,
    decimal? PatternScoreWeight,
    int ColumnCount,
    int SampleCount,
    int RoundCount,
    int ExactCount,
    int RobustSuccessCount,
    double AverageCorrect,
    double AverageRoi,
    decimal TotalNetProfit);

public sealed record AutopsyRoundDetailResponseDto(
    int RoundId,
    IReadOnlyList<AutopsyResultDto> Results,
    IReadOnlyList<string> Warnings);

public sealed record AutopsyResultDto(
    string SourceName,
    int? SourceRunId,
    decimal? ThirdSelectionThreshold,
    decimal? ThirdChoiceMinRatio,
    decimal? UniformBlend,
    decimal? ProbabilitySmoothing,
    decimal? PatternScoreWeight,
    int ColumnCount,
    decimal Cost,
    int CorrectCount,
    int BestHitCount,
    int Hit15Count,
    int Hit14Count,
    int Hit13Count,
    int Hit12Count,
    decimal GrossPrize,
    decimal NetProfit,
    double ROI,
    bool FoundExact,
    string? ResultPattern,
    DateTime CreatedAt);

public sealed record AutopsyChartDataResponseDto(
    IReadOnlyList<AutopsyChartPointDto> Points,
    IReadOnlyList<AutopsyHeatmapCellDto> Heatmap,
    IReadOnlyList<string> Warnings);

public sealed record AutopsyChartPointDto(
    int RoundId,
    decimal? X,
    decimal? Y,
    decimal? Z,
    int? SourceRunId,
    int ColumnCount,
    int CorrectCount,
    decimal Cost,
    decimal GrossPrize,
    decimal NetProfit,
    double ROI,
    bool FoundExact,
    string SourceName,
    string? ResultPattern);

public sealed record AutopsyHeatmapCellDto(
    decimal XMin,
    decimal XMax,
    decimal YMin,
    decimal YMax,
    int SampleCount,
    int ExactCount,
    int Hit14PlusCount,
    double AverageCorrect,
    double AverageRoi,
    double PositiveRoiRate);

public sealed record AutopsyStabilityResponseDto(
    IReadOnlyList<AutopsyStableRegionDto> Regions,
    IReadOnlyList<string> Warnings);

public sealed record AutopsyStableRegionDto(
    decimal XMin,
    decimal XMax,
    decimal YMin,
    decimal YMax,
    decimal ZMin,
    decimal ZMax,
    int SampleCount,
    int RoundCount,
    double AverageCorrect,
    double AverageRoi,
    double PositiveRoiRate,
    int ExactCount,
    int RobustSuccessCount);

public sealed record AutopsySeedNeighborhoodsResponseDto(
    IReadOnlyList<AutopsySeedNeighborhoodDto> Neighborhoods,
    IReadOnlyList<string> Warnings);

public sealed record AutopsySeedNeighborhoodDto(
    int SeedRoundId,
    int SourceRunId,
    int ColumnCount,
    decimal ThirdSelectionThreshold,
    decimal UniformBlend,
    decimal PatternScoreWeight,
    int NeighborCount,
    int RoundCount,
    double AverageCorrect,
    double AverageRoi,
    double PositiveRoiRate,
    int ExactCount);

public sealed record AutopsyLeaveOneRoundOutResponseDto(
    IReadOnlyList<AutopsyLeaveOneRoundOutDto> Results,
    IReadOnlyList<string> Warnings);

public sealed record AutopsyLeaveOneRoundOutDto(
    int TestRoundId,
    bool HasRegion,
    decimal? XMin,
    decimal? XMax,
    decimal? YMin,
    decimal? YMax,
    decimal? ZMin,
    decimal? ZMax,
    int TrainRoundCount,
    int TrainRobustSuccessCount,
    int TestSampleCount,
    double TestAverageCorrect,
    int TestBestCorrect,
    double TestAverageRoi,
    double TestPositiveRoiRate,
    int TestExactCount,
    int TrainSampleCount,
    double TrainSuccessRate,
    double TestSuccessRate,
    bool TestHasExact);

public sealed record RecommendedStrategiesResponseDto(
    IReadOnlyList<RecommendedStrategyDto> Strategies,
    IReadOnlyList<string> Warnings);

public sealed record RecommendedStrategyDto(
    int Rank,
    string Source,
    int ColumnCount,
    decimal Cost,
    decimal ThirdSelectionThreshold,
    decimal ThirdChoiceMinRatio,
    decimal UniformBlend,
    decimal ProbabilitySmoothing,
    decimal PatternScoreWeight,
    int SampleCount,
    int RoundCount,
    int ExactRoundCount,
    int RobustSuccessCount,
    int PositiveRoiCount,
    int MaxCorrect,
    double AverageCorrect,
    decimal TotalNetProfit,
    double AverageRoi,
    int? SourceRoundId = null,
    int? SourceRunId = null,
    int MinI15WinnerCount = 1,
    int MaxI15WinnerCount = 20,
    int InitialTopCandidateLimit = 3200000,
    int DiversePrePoolLimit = 750000,
    int ApiBudgetMultiplier = 1000,
    int ApiConcurrency = 6,
    int MinHammingDistance = 3,
    int MinHammingDistanceFinal = 2,
    int MonteCarloScenarioCount = 50000,
    decimal WinnerPatternWeight = 0.45m,
    decimal RecentPatternWeight = 0.20m,
    decimal PreviousWeekPatternWeight = 0.12m,
    decimal SurpriseBalanceWeight = 0.30m);

public sealed record RoundsMatchesResponseDto(
    int RoundId,
    string RoundName,
    IReadOnlyList<CurrentRoundMatchDto> Matches,
    string Disclaimer);

public sealed record RoundProbabilitiesResponseDto(
    int RoundId,
    string RoundName,
    IReadOnlyList<RoundMatchProbabilityDto> Matches,
    string Disclaimer);

public sealed record RoundMatchProbabilityDto(
    int MatchOrder,
    string HomeTeamName,
    string AwayTeamName,
    string? HomeTeamLogoUrl,
    string? AwayTeamLogoUrl,
    ProbabilityDto Probabilities,
    double ModelConfidence,
    int SampleSize,
    IReadOnlyList<InsightComponentDto> Components);

public sealed record CoverageSelectionDto(
    int MatchOrder,
    IReadOnlyList<string> Symbols);

public sealed record MatchProbabilityInputDto(
    int MatchOrder,
    double One,
    double Draw,
    double Two);

public sealed record CoverageGenerateRequestDto(
    int RoundId,
    IReadOnlyList<CoverageSelectionDto> Selections,
    string? CoverageTarget = "13",
    int? MaxColumns = null,
    decimal? MaxCost = null,
    decimal? UnitCost = null,
    IReadOnlyList<MatchProbabilityInputDto>? Probabilities = null);

public sealed record CouponLineDto(
    int Index,
    string Line,
    double Score);

public sealed record SymbolDistributionDto(
    int MatchOrder,
    int Count1,
    int CountX,
    int Count2,
    double Ratio1,
    double RatioX,
    double Ratio2);

public sealed record CoverageGenerateResponseDto(
    int RoundId,
    string CoverageTarget,
    long RawColumnCount,
    int GeneratedColumnCount,
    decimal UnitCost,
    decimal EstimatedCost,
    int MaxColumns,
    decimal MaxCost,
    IReadOnlyList<CouponLineDto> Coupons,
    IReadOnlyList<SymbolDistributionDto> SymbolDistribution,
    IReadOnlyList<string> Warnings,
    string Disclaimer);

public sealed record PortfolioCandidateCouponDto(
    string Line,
    double? Score = null);

public sealed record PortfolioOptimizeRequestDto(
    int RoundId,
    IReadOnlyList<PortfolioCandidateCouponDto>? CandidateCoupons = null,
    IReadOnlyList<CoverageSelectionDto>? Selections = null,
    IReadOnlyList<MatchProbabilityInputDto>? Probabilities = null,
    int? MaxColumns = null,
    decimal? MaxCost = null,
    decimal? UnitCost = null,
    double? ProbabilityWeight = null,
    double? DiversityWeight = null);

public sealed record PortfolioOptimizeResponseDto(
    int RoundId,
    int CandidateCount,
    int SelectedColumnCount,
    decimal UnitCost,
    decimal EstimatedCost,
    IReadOnlyList<CouponLineDto> Coupons,
    IReadOnlyList<SymbolDistributionDto> SymbolDistribution,
    PortfolioRiskSummaryDto RiskSummary,
    IReadOnlyList<string> Warnings,
    string Disclaimer);

public sealed record PortfolioRiskSummaryDto(
    double AveragePairwiseDistance,
    double MaxSingleSymbolRatio,
    IReadOnlyList<string> ConcentrationWarnings);

public sealed record SubscriptionMeResponseDto(
    string UserId,
    bool IsAuthenticated,
    string? Email,
    string? DisplayName,
    string Tier,
    SubscriptionFeatureFlagsDto Features,
    SubscriptionLimitsDto Limits,
    string Disclaimer);

public sealed record SubscriptionFeatureFlagsDto(
    bool CanUseCoverage13,
    bool CanUseCoverage14,
    bool CanExport,
    bool CanRunBacktest,
    bool CanViewAuditReports,
    bool CanUseApi);

public sealed record SubscriptionLimitsDto(
    int WeeklySampleAnalysisLimit,
    int MaxCoverageColumns,
    int MaxPortfolioColumns,
    int RequestLimitPerHour);

public sealed record CouponExportRequestDto(
    int? RoundId,
    string Format,
    IReadOnlyList<string> Coupons,
    string? FileName = null);

public sealed record CouponExportResponseDto(
    string FileName,
    string ContentType,
    string Base64Content,
    int CouponCount,
    DateTimeOffset ExportedAt,
    string Disclaimer);

public sealed record AuthRegisterRequestDto(
    string Email,
    string Password,
    string? DisplayName,
    bool IsAgeConfirmed,
    bool HasAcceptedTerms);

public sealed record AuthLoginRequestDto(
    string Email,
    string Password);

public sealed record AuthResponseDto(
    string AccessToken,
    SubscriptionMeResponseDto User);

public sealed record SubscriptionChangeRequestDto(
    string Tier);
