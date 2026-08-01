using Microsoft.Data.SqlClient;
using SporTotoFomApp.Api.Database;
using SporTotoFomApp.Api.Models;

namespace SporTotoFomApp.Api.Data;

public sealed class AutopsyRepository
{
    private const int DefaultMaxColumnCount = 100;
    private const decimal CouponUnitCost = 10m;

    private readonly IDbConnectionFactory _connectionFactory;

    public AutopsyRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<AutopsyRoundsResponseDto> GetRoundsAsync(
        int maxColumnCount = DefaultMaxColumnCount,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        await EnsureSchemaAsync(cancellationToken);

        var plans = new[]
        {
            new QueryPlan("normal", 30, 1, 100000),
            new QueryPlan("hafif", 20, 50, 50000)
        };

        var rounds = await ExecuteWithFallbackAsync(
            plans,
            plan => LoadRoundsAsync(maxColumnCount, plan, cancellationToken),
            warnings,
            static () => []);

        return new AutopsyRoundsResponseDto(rounds, warnings);
    }

    public async Task<AutopsySummaryResponseDto> GetSummaryAsync(
        int maxColumnCount = DefaultMaxColumnCount,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        await EnsureSchemaAsync(cancellationToken);

        var totals = await ExecuteWithFallbackAsync(
            [new QueryPlan("normal", 30, 1, 0), new QueryPlan("hafif", 15, 250, 0)],
            plan => LoadSummaryTotalsAsync(maxColumnCount, plan, cancellationToken),
            warnings,
            static () => new SummaryTotals(0, 0, 0, 0));

        var rows = await LoadRowsWithFallbackAsync(
            roundId: null,
            minCorrect: 0,
            positiveRoiOnly: false,
            exactOnly: false,
            maxColumnCount,
            warnings,
            cancellationToken);

        var bestRounds = rows
            .GroupBy(x => x.RoundId)
            .Select(g =>
            {
                var best = g.OrderByDescending(x => x.FoundExact)
                    .ThenByDescending(x => x.CorrectCount)
                    .ThenByDescending(x => x.NetProfit)
                    .ThenByDescending(x => x.ROI)
                    .First();
                return new AutopsyRoundSummaryDto(
                    g.Key,
                    best.RoundName,
                    g.Count(),
                    g.Count(x => x.FoundExact),
                    g.Count(x => x.CorrectCount >= 14),
                    g.Count(x => x.ROI > 0 || x.NetProfit > 0),
                    g.Max(x => x.CorrectCount),
                    g.Max(x => x.NetProfit),
                    g.Max(x => x.ROI));
            })
            .OrderByDescending(x => x.Exact15Count)
            .ThenByDescending(x => x.Hit14PlusCount)
            .ThenByDescending(x => x.BestNetProfit)
            .ThenByDescending(x => x.BestRoi)
            .Take(10)
            .ToList();

        var bestParameters = rows
            .Where(x => x.ThirdChoiceMinRatio.HasValue &&
                        x.ProbabilityUniformBlend.HasValue &&
                        x.PatternScoreWeight.HasValue)
            .GroupBy(x => new
            {
                x.ThirdChoiceMinRatio,
                x.ProbabilityUniformBlend,
                x.PatternScoreWeight,
                x.ColumnCount
            })
            .Select(g => new AutopsyParameterSummaryDto(
                g.Key.ThirdChoiceMinRatio,
                g.Key.ThirdChoiceMinRatio,
                g.Key.ProbabilityUniformBlend,
                g.Key.ProbabilityUniformBlend,
                g.Key.PatternScoreWeight,
                g.Key.ColumnCount,
                g.Count(),
                g.Select(x => x.RoundId).Distinct().Count(),
                g.Count(x => x.FoundExact),
                g.Count(x => x.CorrectCount >= 14 && (x.ROI > 0 || x.NetProfit > 0)),
                g.Average(x => x.CorrectCount),
                g.Average(x => x.ROI),
                g.Sum(x => x.NetProfit)))
            .OrderByDescending(x => x.ExactCount)
            .ThenByDescending(x => x.RobustSuccessCount)
            .ThenByDescending(x => x.TotalNetProfit)
            .ThenByDescending(x => x.AverageRoi)
            .Take(15)
            .ToList();

        return new AutopsySummaryResponseDto(
            totals.TotalAttempts,
            totals.Exact15Count,
            totals.Hit14PlusCount,
            totals.PositiveRoiCount,
            bestRounds,
            bestParameters,
            warnings);
    }

    public async Task<AutopsyRoundDetailResponseDto> GetRoundDetailsAsync(
        int roundId,
        int maxColumnCount = DefaultMaxColumnCount,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        await EnsureSchemaAsync(cancellationToken);

        var rows = await LoadRowsWithFallbackAsync(
            roundId,
            minCorrect: 0,
            positiveRoiOnly: false,
            exactOnly: false,
            maxColumnCount,
            warnings,
            cancellationToken);

        return new AutopsyRoundDetailResponseDto(
            roundId,
            rows.Select(ToResultDto).ToList(),
            warnings);
    }

    public async Task<AutopsyChartDataResponseDto> GetChartDataAsync(
        int? roundId,
        int minCorrect,
        bool positiveRoiOnly,
        bool exactOnly,
        int maxColumnCount,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        await EnsureSchemaAsync(cancellationToken);

        var rows = await LoadRowsWithFallbackAsync(
            roundId,
            minCorrect,
            positiveRoiOnly,
            exactOnly,
            NormalizeMaxColumn(maxColumnCount),
            warnings,
            cancellationToken);

        return new AutopsyChartDataResponseDto(
            rows.Select(x => new AutopsyChartPointDto(
                    x.RoundId,
                    x.ThirdChoiceMinRatio,
                    x.ProbabilityUniformBlend,
                    x.PatternScoreWeight,
                    x.SourceRunId,
                    x.ColumnCount,
                    x.CorrectCount,
                    x.Cost,
                    x.GrossPrize,
                    x.NetProfit,
                    x.ROI,
                    x.FoundExact,
                    x.SourceName,
                    x.ResultPattern))
                .ToList(),
            BuildHeatmap(rows),
            warnings);
    }

    public async Task<AutopsyStabilityResponseDto> GetStabilityAsync(
        int maxColumnCount = DefaultMaxColumnCount,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        await EnsureSchemaAsync(cancellationToken);
        var rows = await LoadRowsWithFallbackAsync(
            roundId: null,
            minCorrect: 0,
            positiveRoiOnly: false,
            exactOnly: false,
            NormalizeMaxColumn(maxColumnCount),
            warnings,
            cancellationToken,
            richLimit: 250000,
            richSampleModulo: 250);

        return new AutopsyStabilityResponseDto(BuildStableRegions(rows).Take(50).ToList(), warnings);
    }

    public async Task<AutopsySeedNeighborhoodsResponseDto> GetSeedNeighborhoodsAsync(
        int maxColumnCount = DefaultMaxColumnCount,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        await EnsureSchemaAsync(cancellationToken);

        var rows = await LoadRowsWithFallbackAsync(
            roundId: null,
            minCorrect: 0,
            positiveRoiOnly: false,
            exactOnly: false,
            NormalizeMaxColumn(maxColumnCount),
            warnings,
            cancellationToken,
            richLimit: 250000,
            richSampleModulo: 250);

        var seeds = rows
            .Where(x => x.FoundExact &&
                        x.ThirdChoiceMinRatio.HasValue &&
                        x.ProbabilityUniformBlend.HasValue &&
                        x.PatternScoreWeight.HasValue)
            .OrderByDescending(x => x.NetProfit)
            .ThenByDescending(x => x.ROI)
            .Take(50)
            .ToList();

        var result = new List<AutopsySeedNeighborhoodDto>();
        foreach (var seed in seeds)
        {
            var neighbors = rows
                .Where(x => x.ThirdChoiceMinRatio.HasValue &&
                            x.ProbabilityUniformBlend.HasValue &&
                            x.PatternScoreWeight.HasValue &&
                            Math.Abs(x.ThirdChoiceMinRatio.Value - seed.ThirdChoiceMinRatio!.Value) <= 0.02m &&
                            Math.Abs(x.ProbabilityUniformBlend.Value - seed.ProbabilityUniformBlend!.Value) <= 0.02m &&
                            Math.Abs(x.PatternScoreWeight.Value - seed.PatternScoreWeight!.Value) <= 0.05m)
                .ToList();

            if (neighbors.Count == 0)
            {
                continue;
            }

            result.Add(new AutopsySeedNeighborhoodDto(
                seed.RoundId,
                seed.SourceRunId ?? 0,
                seed.ColumnCount,
                seed.ThirdChoiceMinRatio!.Value,
                seed.ProbabilityUniformBlend!.Value,
                seed.PatternScoreWeight!.Value,
                neighbors.Count,
                neighbors.Select(x => x.RoundId).Distinct().Count(),
                neighbors.Average(x => x.CorrectCount),
                neighbors.Average(x => x.ROI),
                neighbors.Count(x => x.ROI > 0 || x.NetProfit > 0) / (double)neighbors.Count,
                neighbors.Count(x => x.FoundExact)));
        }

        return new AutopsySeedNeighborhoodsResponseDto(result, warnings);
    }

    public async Task<AutopsyLeaveOneRoundOutResponseDto> GetLeaveOneRoundOutAsync(
        int maxColumnCount = DefaultMaxColumnCount,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        await EnsureSchemaAsync(cancellationToken);
        var rows = await LoadRowsWithFallbackAsync(
            roundId: null,
            minCorrect: 0,
            positiveRoiOnly: false,
            exactOnly: false,
            NormalizeMaxColumn(maxColumnCount),
            warnings,
            cancellationToken,
            richLimit: 250000,
            richSampleModulo: 250);

        var result = new List<AutopsyLeaveOneRoundOutDto>();
        foreach (var roundId in rows.Select(x => x.RoundId).Distinct().OrderBy(x => x))
        {
            var trainRows = rows.Where(x => x.RoundId != roundId).ToList();
            var region = BuildStableRegions(trainRows).FirstOrDefault();
            if (region == null)
            {
                result.Add(new AutopsyLeaveOneRoundOutDto(roundId, false, null, null, null, null, null, null, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, false));
                continue;
            }

            var testRows = rows
                .Where(x => x.RoundId == roundId &&
                            x.ThirdChoiceMinRatio >= region.XMin &&
                            x.ThirdChoiceMinRatio < region.XMax &&
                            x.ProbabilityUniformBlend >= region.YMin &&
                            x.ProbabilityUniformBlend < region.YMax &&
                            x.PatternScoreWeight >= region.ZMin &&
                            x.PatternScoreWeight < region.ZMax)
                .ToList();

            result.Add(new AutopsyLeaveOneRoundOutDto(
                roundId,
                true,
                region.XMin,
                region.XMax,
                region.YMin,
                region.YMax,
                region.ZMin,
                region.ZMax,
                trainRows.Select(x => x.RoundId).Distinct().Count(),
                region.RobustSuccessCount,
                testRows.Count,
                testRows.Count == 0 ? 0 : testRows.Average(x => x.CorrectCount),
                testRows.Count == 0 ? 0 : testRows.Max(x => x.CorrectCount),
                testRows.Count == 0 ? 0 : testRows.Average(x => x.ROI),
                testRows.Count == 0 ? 0 : testRows.Count(x => x.ROI > 0 || x.NetProfit > 0) / (double)testRows.Count,
                testRows.Count(x => x.FoundExact),
                region.SampleCount,
                region.SampleCount == 0 ? 0 : region.RobustSuccessCount / (double)region.SampleCount,
                testRows.Count == 0
                    ? 0
                    : testRows.Count(x => x.CorrectCount >= 14 && (x.ROI > 0 || x.NetProfit > 0)) / (double)testRows.Count,
                testRows.Any(x => x.FoundExact)));
        }

        return new AutopsyLeaveOneRoundOutResponseDto(result, warnings);
    }

    public async Task<RecommendedStrategiesResponseDto> GetRecommendedStrategiesAsync(
        int limit,
        int maxColumnCount,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        await EnsureSchemaAsync(cancellationToken);

        var rows = await LoadRowsWithFallbackAsync(
            roundId: null,
            minCorrect: 0,
            positiveRoiOnly: false,
            exactOnly: false,
            NormalizeMaxColumn(maxColumnCount),
            warnings,
            cancellationToken,
            richLimit: 80000,
            richSampleModulo: 100);

        var grouped = rows
            .Where(x => x.ThirdChoiceMinRatio.HasValue &&
                        x.ProbabilityUniformBlend.HasValue &&
                        x.PatternScoreWeight.HasValue &&
                        (x.FoundExact || x.CorrectCount >= 14 || x.ROI > 0 || x.NetProfit > 0))
            .GroupBy(x => new
            {
                    x.ColumnCount,
                    Third = x.ThirdChoiceMinRatio!.Value,
                    Blend = x.ProbabilityUniformBlend!.Value,
                    Pattern = x.PatternScoreWeight!.Value,
                    x.I15Min,
                    x.I15Max,
                    x.InitialTopCandidateLimit,
                    x.DiversePrePoolLimit,
                    x.ApiBudgetMultiplier,
                    x.ApiConcurrency,
                    x.MinHammingDistance,
                    x.MinHammingDistanceFinal,
                    x.MonteCarloScenarioCount,
                    x.WinnerPatternWeight,
                    x.RecentPatternWeight,
                    x.PreviousWeekPatternWeight,
                    x.SurpriseBalanceWeight
            })
            .Select(g =>
            {
                var exactRoundCount = g.Where(x => x.FoundExact).Select(x => x.RoundId).Distinct().Count();
                var robustCount = g.Count(x => x.CorrectCount >= 14 && (x.ROI > 0 || x.NetProfit > 0));
                var positiveRoiCount = g.Count(x => x.ROI > 0 || x.NetProfit > 0);
                var sample = g
                    .OrderByDescending(x => x.FoundExact)
                    .ThenByDescending(x => x.CorrectCount)
                    .ThenByDescending(x => x.NetProfit)
                    .ThenByDescending(x => x.ROI)
                    .ThenBy(x => x.ColumnCount)
                    .First();
                var source = exactRoundCount > 0
                    ? "autopsy-exact"
                    : robustCount > 0 ? "autopsy-robust" : positiveRoiCount > 0 ? "autopsy-positive-roi" : "autopsy-low-column";
                return new RecommendedStrategyDto(
                    0,
                    source,
                    g.Key.ColumnCount,
                    g.Key.ColumnCount * CouponUnitCost,
                    g.Key.Third,
                    g.Key.Third,
                    g.Key.Blend,
                    g.Key.Blend,
                    g.Key.Pattern,
                    g.Count(),
                    g.Select(x => x.RoundId).Distinct().Count(),
                    exactRoundCount,
                    robustCount,
                    positiveRoiCount,
                    g.Max(x => x.CorrectCount),
                    g.Average(x => x.CorrectCount),
                    g.Sum(x => x.NetProfit),
                    g.Average(x => x.ROI),
                    SourceRoundId: sample.RoundId,
                    SourceRunId: sample.SourceRunId,
                    MinI15WinnerCount: g.Key.I15Min,
                    MaxI15WinnerCount: g.Key.I15Max,
                    InitialTopCandidateLimit: g.Key.InitialTopCandidateLimit,
                    DiversePrePoolLimit: g.Key.DiversePrePoolLimit,
                    ApiBudgetMultiplier: g.Key.ApiBudgetMultiplier,
                    ApiConcurrency: g.Key.ApiConcurrency,
                    MinHammingDistance: g.Key.MinHammingDistance,
                    MinHammingDistanceFinal: g.Key.MinHammingDistanceFinal,
                    MonteCarloScenarioCount: g.Key.MonteCarloScenarioCount,
                    WinnerPatternWeight: g.Key.WinnerPatternWeight,
                    RecentPatternWeight: g.Key.RecentPatternWeight,
                    PreviousWeekPatternWeight: g.Key.PreviousWeekPatternWeight,
                    SurpriseBalanceWeight: g.Key.SurpriseBalanceWeight);
            })
            .OrderByDescending(x => x.ExactRoundCount)
            .ThenByDescending(x => x.RobustSuccessCount)
            .ThenByDescending(x => x.PositiveRoiCount)
            .ThenBy(x => x.ColumnCount)
            .ThenByDescending(x => x.TotalNetProfit)
            .ThenByDescending(x => x.AverageRoi)
            .Take(Math.Clamp(limit, 1, 200))
            .Select((x, i) => x with { Rank = i + 1 })
            .ToList();

        if (grouped.Count == 0)
        {
            warnings.Add("Otopsi parametreleri bulunamadi; LearnedPredictionStrategies veya CounterfactualParameterAttempts tablolarinda uygun satir yok.");
        }

        return new RecommendedStrategiesResponseDto(grouped, warnings);
    }

    private async Task<IReadOnlyList<AutopsyDataRow>> LoadRowsWithFallbackAsync(
        int? roundId,
        int minCorrect,
        bool positiveRoiOnly,
        bool exactOnly,
        int maxColumnCount,
        List<string> warnings,
        CancellationToken cancellationToken,
        int richLimit = 50000,
        int richSampleModulo = 100)
    {
        var plans = new[]
        {
            new QueryPlan("normal", 45, Math.Max(1, richSampleModulo), richLimit),
            new QueryPlan("hafif", 25, Math.Max(250, richSampleModulo * 2), Math.Min(richLimit, 50000)),
            new QueryPlan("minimum", 15, Math.Max(1000, richSampleModulo * 4), Math.Min(richLimit, 15000))
        };

        return await ExecuteWithFallbackAsync(
            plans,
            plan => LoadRowsAsync(roundId, minCorrect, positiveRoiOnly, exactOnly, maxColumnCount, plan, cancellationToken),
            warnings,
            static () => []);
    }

    private async Task<IReadOnlyList<AutopsyDataRow>> LoadRowsAsync(
        int? roundId,
        int minCorrect,
        bool positiveRoiOnly,
        bool exactOnly,
        int maxColumnCount,
        QueryPlan plan,
        CancellationToken cancellationToken)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            BuildRowsSql(),
            connection);
        command.CommandTimeout = plan.TimeoutSeconds;
        command.Parameters.AddWithValue("@RoundId", (object?)roundId ?? DBNull.Value);
        command.Parameters.AddWithValue("@MinCorrect", Math.Clamp(minCorrect, 0, 15));
        command.Parameters.AddWithValue("@PositiveRoiOnly", positiveRoiOnly);
        command.Parameters.AddWithValue("@ExactOnly", exactOnly);
        command.Parameters.AddWithValue("@MaxCouponCount", NormalizeMaxColumn(maxColumnCount));
        command.Parameters.AddWithValue("@SampleModulo", Math.Max(plan.SampleModulo, 1));
        command.Parameters.AddWithValue("@Limit", Math.Max(plan.Limit, 1));

        var result = new List<AutopsyDataRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(ReadAutopsyRow(reader));
        }

        return result;
    }

    private async Task<IReadOnlyList<AutopsyRoundDto>> LoadRoundsAsync(
        int maxColumnCount,
        QueryPlan plan,
        CancellationToken cancellationToken)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            """
            WITH Rows AS
            (
                SELECT SourceRoundId AS RoundId, SourceRunId, ActualResultLine, BestHitCount,
                       Hit15Count, NetProfitAmount, Roi, FoundExact, CreatedAt
                FROM dbo.LearnedPredictionStrategies
                WHERE CouponCount <= @MaxCouponCount

                UNION ALL

                SELECT SourceRoundId, SourceRunId, ActualResultLine, BestHitCount,
                       Hit15Count, NetProfitAmount, Roi, FoundExact, CreatedAt
                FROM dbo.CounterfactualParameterAttempts
                WHERE CouponCount <= @MaxCouponCount
                  AND (FoundExact = 1 OR BestHitCount >= 14 OR Roi > 0 OR NetProfitAmount > 0
                       OR ABS(CHECKSUM(SourceRoundId, CouponCount, ThirdChoiceMinRatio, ProbabilityUniformBlend, PatternScoreWeight)) % @SampleModulo = 0)

                UNION ALL

                SELECT rr.RoundId, rr.RunId, rr.ActualResultLine, rr.BestHitCount,
                       rr.Hit15Count, CAST(0 AS DECIMAL(18,2)), CAST(0 AS FLOAT),
                       CAST(CASE WHEN rr.Hit15Count > 0 OR rr.BestHitCount >= 15 THEN 1 ELSE 0 END AS BIT),
                       rr.EvaluatedAt
                FROM dbo.PredictionRunResults rr
                INNER JOIN dbo.PredictionRuns pr ON pr.Id = rr.RunId
                WHERE pr.TotalGenerated <= @MaxCouponCount
            ),
            Ranked AS
            (
                SELECT *,
                       ROW_NUMBER() OVER
                       (
                           PARTITION BY RoundId
                           ORDER BY FoundExact DESC, BestHitCount DESC, NetProfitAmount DESC, Roi DESC, CreatedAt DESC
                       ) AS RoundRank
                FROM Rows
            )
            SELECT
                ranked.RoundId,
                COALESCE(hr.RoundName, CONCAT('Round ', ranked.RoundId)) AS RoundName,
                COALESCE(hr.ResultLine, ranked.ActualResultLine) AS ActualResultLine,
                MAX(CASE WHEN ranked.RoundRank = 1 THEN ranked.SourceRunId END) AS SourceRunId,
                SUM(CASE WHEN ranked.FoundExact = 1 OR ranked.Hit15Count > 0 OR ranked.BestHitCount >= 15 THEN 1 ELSE 0 END) AS ExactCount,
                SUM(CASE WHEN ranked.BestHitCount >= 14 THEN 1 ELSE 0 END) AS Hit14PlusCount,
                SUM(CASE WHEN ranked.Roi > 0 OR ranked.NetProfitAmount > 0 THEN 1 ELSE 0 END) AS PositiveRoiCount,
                COUNT(1) AS AttemptCount,
                MAX(ranked.CreatedAt) AS LastEvaluatedAt
            FROM Ranked ranked
            LEFT JOIN dbo.HistoricalResults hr ON hr.RoundId = ranked.RoundId
            GROUP BY ranked.RoundId, COALESCE(hr.RoundName, CONCAT('Round ', ranked.RoundId)), COALESCE(hr.ResultLine, ranked.ActualResultLine)
            ORDER BY ranked.RoundId DESC;
            """,
            connection);
        command.CommandTimeout = plan.TimeoutSeconds;
        command.Parameters.AddWithValue("@MaxCouponCount", NormalizeMaxColumn(maxColumnCount));
        command.Parameters.AddWithValue("@SampleModulo", Math.Max(plan.SampleModulo, 1));

        var result = new List<AutopsyRoundDto>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new AutopsyRoundDto(
                reader.GetInt32(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetInt32(3),
                reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetInt32(6),
                reader.GetInt32(7),
                reader.IsDBNull(8) ? null : reader.GetDateTime(8)));
        }

        return result;
    }

    private async Task<SummaryTotals> LoadSummaryTotalsAsync(
        int maxColumnCount,
        QueryPlan plan,
        CancellationToken cancellationToken)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            """
            WITH Rows AS
            (
                SELECT BestHitCount, Hit15Count, NetProfitAmount, Roi, FoundExact
                FROM dbo.LearnedPredictionStrategies
                WHERE CouponCount <= @MaxCouponCount

                UNION ALL

                SELECT BestHitCount, Hit15Count, NetProfitAmount, Roi, FoundExact
                FROM dbo.CounterfactualParameterAttempts
                WHERE CouponCount <= @MaxCouponCount
                  AND (@SampleModulo <= 1
                       OR FoundExact = 1 OR BestHitCount >= 14 OR Roi > 0 OR NetProfitAmount > 0
                       OR ABS(CHECKSUM(SourceRoundId, CouponCount, ThirdChoiceMinRatio, ProbabilityUniformBlend, PatternScoreWeight)) % @SampleModulo = 0)

                UNION ALL

                SELECT rr.BestHitCount, rr.Hit15Count, CAST(0 AS DECIMAL(18,2)), CAST(0 AS FLOAT),
                       CAST(CASE WHEN rr.Hit15Count > 0 OR rr.BestHitCount >= 15 THEN 1 ELSE 0 END AS BIT)
                FROM dbo.PredictionRunResults rr
                INNER JOIN dbo.PredictionRuns pr ON pr.Id = rr.RunId
                WHERE pr.TotalGenerated <= @MaxCouponCount
            )
            SELECT
                COUNT(1),
                SUM(CASE WHEN FoundExact = 1 OR Hit15Count > 0 OR BestHitCount >= 15 THEN 1 ELSE 0 END),
                SUM(CASE WHEN BestHitCount >= 14 THEN 1 ELSE 0 END),
                SUM(CASE WHEN Roi > 0 OR NetProfitAmount > 0 THEN 1 ELSE 0 END)
            FROM Rows;
            """,
            connection);
        command.CommandTimeout = plan.TimeoutSeconds;
        command.Parameters.AddWithValue("@MaxCouponCount", NormalizeMaxColumn(maxColumnCount));
        command.Parameters.AddWithValue("@SampleModulo", Math.Max(plan.SampleModulo, 1));

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new SummaryTotals(0, 0, 0, 0);
        }

        return new SummaryTotals(
            reader.IsDBNull(0) ? 0 : reader.GetInt32(0),
            reader.IsDBNull(1) ? 0 : reader.GetInt32(1),
            reader.IsDBNull(2) ? 0 : reader.GetInt32(2),
            reader.IsDBNull(3) ? 0 : reader.GetInt32(3));
    }

    private static string BuildRowsSql()
    {
        return """
            WITH Payouts AS
            (
                SELECT
                    RoundId,
                    COALESCE(MAX(CASE WHEN HitCount = 15 THEN PrizeAmount END), 0) AS Prize15,
                    COALESCE(MAX(CASE WHEN HitCount = 14 THEN PrizeAmount END), 0) AS Prize14,
                    COALESCE(MAX(CASE WHEN HitCount = 13 THEN PrizeAmount END), 0) AS Prize13,
                    COALESCE(MAX(CASE WHEN HitCount = 12 THEN PrizeAmount END), 0) AS Prize12
                FROM dbo.HistoricalResultPayouts
                GROUP BY RoundId
            ),
            Rows AS
            (
                SELECT
                    CAST('Learned' AS NVARCHAR(32)) AS SourceName,
                    l.SourceRoundId AS RoundId,
                    hr.RoundName,
                    l.SourceRunId,
                    l.ActualResultLine,
                    l.CouponCount,
                    CAST(l.ThirdChoiceMinRatio AS DECIMAL(18,8)) AS ThirdChoiceMinRatio,
                    CAST(l.ProbabilityUniformBlend AS DECIMAL(18,8)) AS ProbabilityUniformBlend,
                    CAST(l.PatternScoreWeight AS DECIMAL(18,8)) AS PatternScoreWeight,
                    l.I15Min,
                    l.I15Max,
                    l.InitialTopCandidateLimit,
                    l.DiversePrePoolLimit,
                    l.ApiBudgetMultiplier,
                    l.ApiConcurrency,
                    l.MinHammingDistance,
                    l.MinHammingDistanceFinal,
                    l.MonteCarloScenarioCount,
                    CAST(l.WinnerPatternWeight AS DECIMAL(18,8)) AS WinnerPatternWeight,
                    CAST(l.RecentPatternWeight AS DECIMAL(18,8)) AS RecentPatternWeight,
                    CAST(l.PreviousWeekPatternWeight AS DECIMAL(18,8)) AS PreviousWeekPatternWeight,
                    CAST(l.SurpriseBalanceWeight AS DECIMAL(18,8)) AS SurpriseBalanceWeight,
                    l.BestHitCount,
                    l.AverageHitCount,
                    l.Hit15Count,
                    l.Hit14Count,
                    l.Hit13Count,
                    l.Hit12Count,
                    CASE WHEN l.CostAmount > 0 THEN l.CostAmount ELSE l.CouponCount * 10.0 END AS CostAmount,
                    l.GrossPrizeAmount,
                    CASE WHEN l.NetProfitAmount <> 0 OR l.GrossPrizeAmount <> 0 THEN l.NetProfitAmount ELSE l.GrossPrizeAmount - (l.CouponCount * 10.0) END AS NetProfitAmount,
                    CASE
                        WHEN l.Roi <> 0 THEN l.Roi
                        WHEN l.CouponCount > 0 THEN CAST((l.GrossPrizeAmount - (l.CouponCount * 10.0)) AS FLOAT) / CAST((l.CouponCount * 10.0) AS FLOAT)
                        ELSE 0
                    END AS Roi,
                    l.FoundExact,
                    l.Notes,
                    l.CreatedAt
                FROM dbo.LearnedPredictionStrategies l
                LEFT JOIN dbo.HistoricalResults hr ON hr.RoundId = l.SourceRoundId
                WHERE l.CouponCount <= @MaxCouponCount

                UNION ALL

                SELECT
                    CAST('Attempt' AS NVARCHAR(32)) AS SourceName,
                    a.SourceRoundId,
                    hr.RoundName,
                    a.SourceRunId,
                    a.ActualResultLine,
                    a.CouponCount,
                    CAST(a.ThirdChoiceMinRatio AS DECIMAL(18,8)),
                    CAST(a.ProbabilityUniformBlend AS DECIMAL(18,8)),
                    CAST(a.PatternScoreWeight AS DECIMAL(18,8)),
                    1,
                    20,
                    3200000,
                    750000,
                    1000,
                    6,
                    3,
                    2,
                    50000,
                    CAST(0.45 AS DECIMAL(18,8)),
                    CAST(0.20 AS DECIMAL(18,8)),
                    CAST(0.12 AS DECIMAL(18,8)),
                    CAST(0.30 AS DECIMAL(18,8)),
                    a.BestHitCount,
                    a.AverageHitCount,
                    a.Hit15Count,
                    a.Hit14Count,
                    a.Hit13Count,
                    a.Hit12Count,
                    CASE WHEN a.CostAmount > 0 THEN a.CostAmount ELSE a.CouponCount * 10.0 END,
                    a.GrossPrizeAmount,
                    CASE WHEN a.NetProfitAmount <> 0 OR a.GrossPrizeAmount <> 0 THEN a.NetProfitAmount ELSE a.GrossPrizeAmount - (a.CouponCount * 10.0) END,
                    CASE
                        WHEN a.Roi <> 0 THEN a.Roi
                        WHEN a.CouponCount > 0 THEN CAST((a.GrossPrizeAmount - (a.CouponCount * 10.0)) AS FLOAT) / CAST((a.CouponCount * 10.0) AS FLOAT)
                        ELSE 0
                    END,
                    a.FoundExact,
                    a.AttemptMode,
                    a.CreatedAt
                FROM dbo.CounterfactualParameterAttempts a
                LEFT JOIN dbo.HistoricalResults hr ON hr.RoundId = a.SourceRoundId
                WHERE a.CouponCount <= @MaxCouponCount
                  AND
                  (
                      a.FoundExact = 1
                      OR a.BestHitCount >= 14
                      OR a.Roi > 0
                      OR a.NetProfitAmount > 0
                      OR @SampleModulo <= 1
                      OR ABS(CHECKSUM(a.SourceRoundId, a.CouponCount, a.ThirdChoiceMinRatio, a.ProbabilityUniformBlend, a.PatternScoreWeight)) % @SampleModulo = 0
                  )

                UNION ALL

                SELECT
                    CAST('PredictionRun' AS NVARCHAR(32)),
                    rr.RoundId,
                    hr.RoundName,
                    rr.RunId,
                    rr.ActualResultLine,
                    pr.TotalGenerated,
                    CAST(info.ThirdChoiceMinRatio AS DECIMAL(18,8)),
                    CAST(info.ProbabilityUniformBlend AS DECIMAL(18,8)),
                    CAST(info.PatternScoreWeight AS DECIMAL(18,8)),
                    COALESCE(info.I15Min, 1),
                    COALESCE(info.I15Max, 20),
                    COALESCE(info.InitialTopCandidateLimit, 3200000),
                    COALESCE(info.DiversePrePoolLimit, 750000),
                    COALESCE(info.ApiBudgetMultiplier, 1000),
                    COALESCE(info.ApiConcurrency, 6),
                    COALESCE(info.MinHammingDistance, 3),
                    COALESCE(info.MinHammingDistanceFinal, 2),
                    COALESCE(info.MonteCarloScenarioCount, 50000),
                    CAST(COALESCE(info.WinnerPatternWeight, 0.45) AS DECIMAL(18,8)),
                    CAST(COALESCE(info.RecentPatternWeight, 0.20) AS DECIMAL(18,8)),
                    CAST(COALESCE(info.PreviousWeekPatternWeight, 0.12) AS DECIMAL(18,8)),
                    CAST(COALESCE(info.SurpriseBalanceWeight, 0.30) AS DECIMAL(18,8)),
                    rr.BestHitCount,
                    rr.AverageHitCount,
                    rr.Hit15Count,
                    rr.Hit14Count,
                    rr.Hit13Count,
                    rr.Hit12Count,
                    pr.TotalGenerated * 10.0,
                    rr.Hit15Count * COALESCE(p.Prize15, 0)
                        + rr.Hit14Count * COALESCE(p.Prize14, 0)
                        + rr.Hit13Count * COALESCE(p.Prize13, 0)
                        + rr.Hit12Count * COALESCE(p.Prize12, 0),
                    rr.Hit15Count * COALESCE(p.Prize15, 0)
                        + rr.Hit14Count * COALESCE(p.Prize14, 0)
                        + rr.Hit13Count * COALESCE(p.Prize13, 0)
                        + rr.Hit12Count * COALESCE(p.Prize12, 0)
                        - pr.TotalGenerated * 10.0,
                    CASE
                        WHEN pr.TotalGenerated > 0 THEN
                            CAST(
                                rr.Hit15Count * COALESCE(p.Prize15, 0)
                                + rr.Hit14Count * COALESCE(p.Prize14, 0)
                                + rr.Hit13Count * COALESCE(p.Prize13, 0)
                                + rr.Hit12Count * COALESCE(p.Prize12, 0)
                                - pr.TotalGenerated * 10.0
                                AS FLOAT
                            ) / CAST(pr.TotalGenerated * 10.0 AS FLOAT)
                        ELSE 0
                    END,
                    CAST(CASE WHEN rr.Hit15Count > 0 OR rr.BestHitCount >= 15 THEN 1 ELSE 0 END AS BIT),
                    pr.Notes,
                    rr.EvaluatedAt
                FROM dbo.PredictionRunResults rr
                INNER JOIN dbo.PredictionRuns pr ON pr.Id = rr.RunId
                LEFT JOIN dbo.PredictionRunModelInfo info ON info.RunId = rr.RunId
                LEFT JOIN dbo.HistoricalResults hr ON hr.RoundId = rr.RoundId
                LEFT JOIN Payouts p ON p.RoundId = rr.RoundId
                WHERE pr.TotalGenerated <= @MaxCouponCount
            ),
            Ranked AS
            (
                SELECT *,
                    ROW_NUMBER() OVER
                    (
                        PARTITION BY RoundId, SourceName, SourceRunId, CouponCount, ThirdChoiceMinRatio, ProbabilityUniformBlend, PatternScoreWeight,
                                     I15Min, I15Max, InitialTopCandidateLimit, DiversePrePoolLimit, ApiBudgetMultiplier,
                                     ApiConcurrency, MinHammingDistance, MinHammingDistanceFinal, MonteCarloScenarioCount,
                                     WinnerPatternWeight, RecentPatternWeight, PreviousWeekPatternWeight, SurpriseBalanceWeight
                        ORDER BY FoundExact DESC, Hit15Count DESC, BestHitCount DESC, NetProfitAmount DESC, Roi DESC, CreatedAt DESC
                    ) AS RowNo
                FROM Rows
            )
            SELECT TOP (@Limit)
                SourceName,
                RoundId,
                RoundName,
                SourceRunId,
                ActualResultLine,
                CouponCount,
                ThirdChoiceMinRatio,
                ProbabilityUniformBlend,
                PatternScoreWeight,
                I15Min,
                I15Max,
                InitialTopCandidateLimit,
                DiversePrePoolLimit,
                ApiBudgetMultiplier,
                ApiConcurrency,
                MinHammingDistance,
                MinHammingDistanceFinal,
                MonteCarloScenarioCount,
                WinnerPatternWeight,
                RecentPatternWeight,
                PreviousWeekPatternWeight,
                SurpriseBalanceWeight,
                BestHitCount,
                AverageHitCount,
                Hit15Count,
                Hit14Count,
                Hit13Count,
                Hit12Count,
                CostAmount,
                GrossPrizeAmount,
                NetProfitAmount,
                Roi,
                FoundExact,
                Notes,
                CreatedAt
            FROM Ranked
            WHERE RowNo = 1
              AND (@RoundId IS NULL OR RoundId = @RoundId)
              AND BestHitCount >= @MinCorrect
              AND (@PositiveRoiOnly = 0 OR Roi > 0 OR NetProfitAmount > 0)
              AND (@ExactOnly = 0 OR FoundExact = 1 OR Hit15Count > 0 OR BestHitCount >= 15)
            ORDER BY
                FoundExact DESC,
                CASE WHEN BestHitCount >= 14 AND (Roi > 0 OR NetProfitAmount > 0) THEN 1 ELSE 0 END DESC,
                CASE WHEN Roi > 0 OR NetProfitAmount > 0 THEN 1 ELSE 0 END DESC,
                BestHitCount DESC,
                NetProfitAmount DESC,
                Roi DESC,
                CouponCount ASC,
                CreatedAt DESC;
            """;
    }

    private static AutopsyDataRow ReadAutopsyRow(SqlDataReader reader)
    {
        var cost = reader.GetDecimal(28);
        var gross = reader.GetDecimal(29);
        var net = reader.GetDecimal(30);
        var roi = reader.GetDouble(31);

        return new AutopsyDataRow(
            reader.GetString(0),
            reader.GetInt32(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetInt32(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            reader.GetInt32(5),
            reader.IsDBNull(6) ? null : reader.GetDecimal(6),
            reader.IsDBNull(7) ? null : reader.GetDecimal(7),
            reader.IsDBNull(8) ? null : reader.GetDecimal(8),
            reader.GetInt32(9),
            reader.GetInt32(10),
            reader.GetInt32(11),
            reader.GetInt32(12),
            reader.GetInt32(13),
            reader.GetInt32(14),
            reader.GetInt32(15),
            reader.GetInt32(16),
            reader.GetInt32(17),
            reader.GetDecimal(18),
            reader.GetDecimal(19),
            reader.GetDecimal(20),
            reader.GetDecimal(21),
            reader.GetInt32(22),
            reader.GetDouble(23),
            reader.GetInt32(24),
            reader.GetInt32(25),
            reader.GetInt32(26),
            reader.GetInt32(27),
            cost,
            gross,
            net,
            roi,
            reader.GetBoolean(32),
            reader.IsDBNull(33) ? null : reader.GetString(33),
            reader.GetDateTime(34));
    }

    private static AutopsyResultDto ToResultDto(AutopsyDataRow row)
    {
        return new AutopsyResultDto(
            row.SourceName,
            row.SourceRunId,
            row.ThirdChoiceMinRatio,
            row.ThirdChoiceMinRatio,
            row.ProbabilityUniformBlend,
            row.ProbabilityUniformBlend,
            row.PatternScoreWeight,
            row.ColumnCount,
            row.Cost,
            row.CorrectCount,
            row.CorrectCount,
            row.Hit15Count,
            row.Hit14Count,
            row.Hit13Count,
            row.Hit12Count,
            row.GrossPrize,
            row.NetProfit,
            row.ROI,
            row.FoundExact,
            row.ResultPattern,
            row.CreatedAt);
    }

    private static IReadOnlyList<AutopsyStableRegionDto> BuildStableRegions(IReadOnlyList<AutopsyDataRow> rows)
    {
        return rows
            .Where(x => x.ThirdChoiceMinRatio.HasValue &&
                        x.ProbabilityUniformBlend.HasValue &&
                        x.PatternScoreWeight.HasValue)
            .GroupBy(x => new
            {
                X = FloorToStep(x.ThirdChoiceMinRatio!.Value, 0.02m),
                Y = FloorToStep(x.ProbabilityUniformBlend!.Value, 0.02m),
                Z = FloorToStep(x.PatternScoreWeight!.Value, 0.05m)
            })
            .Select(g =>
            {
                var count = g.Count();
                return new AutopsyStableRegionDto(
                    g.Key.X,
                    g.Key.X + 0.02m,
                    g.Key.Y,
                    g.Key.Y + 0.02m,
                    g.Key.Z,
                    g.Key.Z + 0.05m,
                    count,
                    g.Select(x => x.RoundId).Distinct().Count(),
                    g.Average(x => x.CorrectCount),
                    g.Average(x => x.ROI),
                    count == 0 ? 0 : g.Count(x => x.ROI > 0 || x.NetProfit > 0) / (double)count,
                    g.Count(x => x.FoundExact),
                    g.Count(x => x.CorrectCount >= 14 && (x.ROI > 0 || x.NetProfit > 0)));
            })
            .Where(x => x.RobustSuccessCount > 0)
            .OrderByDescending(x => x.RoundCount)
            .ThenByDescending(x => x.RobustSuccessCount)
            .ThenByDescending(x => x.PositiveRoiRate)
            .ThenByDescending(x => x.AverageCorrect)
            .ThenByDescending(x => x.AverageRoi)
            .ToList();
    }

    private static IReadOnlyList<AutopsyHeatmapCellDto> BuildHeatmap(IReadOnlyList<AutopsyDataRow> rows)
    {
        return rows
            .Where(x => x.ThirdChoiceMinRatio.HasValue &&
                        x.ProbabilityUniformBlend.HasValue)
            .GroupBy(x => new
            {
                X = FloorToStep(x.ThirdChoiceMinRatio!.Value, 0.02m),
                Y = FloorToStep(x.ProbabilityUniformBlend!.Value, 0.02m)
            })
            .Select(g =>
            {
                var count = g.Count();
                return new AutopsyHeatmapCellDto(
                    g.Key.X,
                    g.Key.X + 0.02m,
                    g.Key.Y,
                    g.Key.Y + 0.02m,
                    count,
                    g.Count(x => x.FoundExact),
                    g.Count(x => x.CorrectCount >= 14),
                    g.Average(x => x.CorrectCount),
                    g.Average(x => x.ROI),
                    count == 0 ? 0 : g.Count(x => x.ROI > 0 || x.NetProfit > 0) / (double)count);
            })
            .OrderByDescending(x => x.ExactCount)
            .ThenByDescending(x => x.Hit14PlusCount)
            .ThenByDescending(x => x.PositiveRoiRate)
            .ThenByDescending(x => x.AverageCorrect)
            .Take(1000)
            .ToList();
    }

    private static decimal FloorToStep(decimal value, decimal step)
    {
        return Math.Floor(value / step) * step;
    }

    private async Task EnsureSchemaAsync(CancellationToken cancellationToken)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            """
            IF OBJECT_ID('dbo.HistoricalResults', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.HistoricalResults
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_HistoricalResults PRIMARY KEY,
                    RoundId INT NULL,
                    ResultLine CHAR(15) NULL,
                    SeasonYear INT NULL,
                    WeekNumber INT NULL,
                    RoundName NVARCHAR(100) NULL,
                    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HistoricalResults_CreatedAt_Autopsy DEFAULT SYSDATETIME()
                );
            END;

            IF COL_LENGTH('dbo.HistoricalResults', 'RoundName') IS NULL
                ALTER TABLE dbo.HistoricalResults ADD RoundName NVARCHAR(100) NULL;

            IF COL_LENGTH('dbo.HistoricalResults', 'SeasonYear') IS NULL
                ALTER TABLE dbo.HistoricalResults ADD SeasonYear INT NULL;

            IF COL_LENGTH('dbo.HistoricalResults', 'WeekNumber') IS NULL
                ALTER TABLE dbo.HistoricalResults ADD WeekNumber INT NULL;

            IF OBJECT_ID('dbo.HistoricalResultPayouts', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.HistoricalResultPayouts
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_HistoricalResultPayouts_Autopsy PRIMARY KEY,
                    HistoricalResultId INT NULL,
                    RoundId INT NULL,
                    HitCount INT NOT NULL,
                    WinnerCount INT NULL,
                    PrizeAmount DECIMAL(18,2) NULL,
                    PrizeAmountText NVARCHAR(100) NULL,
                    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HistoricalResultPayouts_CreatedAt_Autopsy DEFAULT SYSDATETIME()
                );
            END;

            IF OBJECT_ID('dbo.PredictionRuns', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.PredictionRuns
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PredictionRuns_Autopsy PRIMARY KEY,
                    TotalRequested INT NOT NULL CONSTRAINT DF_PredictionRuns_TotalRequested_Autopsy DEFAULT 0,
                    TotalGenerated INT NOT NULL CONSTRAINT DF_PredictionRuns_TotalGenerated_Autopsy DEFAULT 0,
                    Notes NVARCHAR(MAX) NULL,
                    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_PredictionRuns_CreatedAt_Autopsy DEFAULT SYSDATETIME()
                );
            END;

            IF OBJECT_ID('dbo.PredictionRunModelInfo', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.PredictionRunModelInfo
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PredictionRunModelInfo_Autopsy PRIMARY KEY,
                    RunId INT NOT NULL,
                    RoundId INT NULL,
                    RoundName NVARCHAR(100) NULL,
                    NesineProgramNo INT NULL,
                    UsedNesinePopularity BIT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_UsedNesinePopularity_Autopsy DEFAULT 0,
                    UsedHeadToHead BIT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_UsedHeadToHead_Autopsy DEFAULT 0,
                    UsedFeatureModel BIT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_UsedFeatureModel_Autopsy DEFAULT 0,
                    I15Min INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_I15Min_Autopsy DEFAULT 1,
                    I15Max INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_I15Max_Autopsy DEFAULT 20,
                    InitialTopCandidateLimit INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_InitialTopCandidateLimit_Autopsy DEFAULT 3200000,
                    DiversePrePoolLimit INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_DiversePrePoolLimit_Autopsy DEFAULT 750000,
                    ApiBudgetMultiplier INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_ApiBudgetMultiplier_Autopsy DEFAULT 1000,
                    ApiConcurrency INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_ApiConcurrency_Autopsy DEFAULT 6,
                    MinHammingDistance INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_MinHammingDistance_Autopsy DEFAULT 3,
                    MinHammingDistanceFinal INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_MinHammingDistanceFinal_Autopsy DEFAULT 2,
                    MonteCarloScenarioCount INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_MonteCarloScenarioCount_Autopsy DEFAULT 50000,
                    ThirdChoiceMinRatio FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_ThirdChoiceRatio_Autopsy DEFAULT 1.01,
                    ProbabilityUniformBlend FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_UniformBlend_Autopsy DEFAULT 0,
                    PatternScoreWeight FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_PatternScoreWeight_Autopsy DEFAULT 0,
                    WinnerPatternWeight FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_WinnerPatternWeight_Autopsy DEFAULT 0.45,
                    RecentPatternWeight FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_RecentPatternWeight_Autopsy DEFAULT 0.20,
                    PreviousWeekPatternWeight FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_PreviousWeekPatternWeight_Autopsy DEFAULT 0.12,
                    SurpriseBalanceWeight FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_SurpriseBalanceWeight_Autopsy DEFAULT 0.30,
                    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_PredictionRunModelInfo_CreatedAt_Autopsy DEFAULT SYSDATETIME()
                );
            END;

            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'I15Min') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD I15Min INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_I15Min_Alter_Autopsy DEFAULT 1 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'I15Max') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD I15Max INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_I15Max_Alter_Autopsy DEFAULT 20 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'InitialTopCandidateLimit') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD InitialTopCandidateLimit INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_InitialTopCandidateLimit_Alter_Autopsy DEFAULT 3200000 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'DiversePrePoolLimit') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD DiversePrePoolLimit INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_DiversePrePoolLimit_Alter_Autopsy DEFAULT 750000 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'ApiBudgetMultiplier') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD ApiBudgetMultiplier INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_ApiBudgetMultiplier_Alter_Autopsy DEFAULT 1000 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'ApiConcurrency') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD ApiConcurrency INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_ApiConcurrency_Alter_Autopsy DEFAULT 6 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'MinHammingDistance') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD MinHammingDistance INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_MinHammingDistance_Alter_Autopsy DEFAULT 3 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'MinHammingDistanceFinal') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD MinHammingDistanceFinal INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_MinHammingDistanceFinal_Alter_Autopsy DEFAULT 2 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'MonteCarloScenarioCount') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD MonteCarloScenarioCount INT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_MonteCarloScenarioCount_Alter_Autopsy DEFAULT 50000 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'ThirdChoiceMinRatio') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD ThirdChoiceMinRatio FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_ThirdChoiceRatio_Alter_Autopsy DEFAULT 1.01 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'ProbabilityUniformBlend') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD ProbabilityUniformBlend FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_UniformBlend_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'PatternScoreWeight') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD PatternScoreWeight FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_PatternScoreWeight_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'WinnerPatternWeight') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD WinnerPatternWeight FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_WinnerPatternWeight_Alter_Autopsy DEFAULT 0.45 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'RecentPatternWeight') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD RecentPatternWeight FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_RecentPatternWeight_Alter_Autopsy DEFAULT 0.20 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'PreviousWeekPatternWeight') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD PreviousWeekPatternWeight FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_PreviousWeekPatternWeight_Alter_Autopsy DEFAULT 0.12 WITH VALUES;
            IF COL_LENGTH('dbo.PredictionRunModelInfo', 'SurpriseBalanceWeight') IS NULL
                ALTER TABLE dbo.PredictionRunModelInfo ADD SurpriseBalanceWeight FLOAT NOT NULL CONSTRAINT DF_PredictionRunModelInfo_SurpriseBalanceWeight_Alter_Autopsy DEFAULT 0.30 WITH VALUES;

            IF OBJECT_ID('dbo.PredictionRunResults', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.PredictionRunResults
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PredictionRunResults_Autopsy PRIMARY KEY,
                    RunId INT NOT NULL,
                    RoundId INT NOT NULL,
                    ActualResultLine CHAR(15) NOT NULL,
                    BestHitCount INT NOT NULL,
                    AverageHitCount FLOAT NOT NULL,
                    Hit15Count INT NOT NULL,
                    Hit14Count INT NOT NULL,
                    Hit13Count INT NOT NULL,
                    Hit12Count INT NOT NULL,
                    EvaluatedAt DATETIME2 NOT NULL CONSTRAINT DF_PredictionRunResults_EvaluatedAt_Autopsy DEFAULT SYSDATETIME()
                );
            END;

            IF OBJECT_ID('dbo.LearnedPredictionStrategies', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.LearnedPredictionStrategies
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_LearnedPredictionStrategies PRIMARY KEY,
                    SearchBatchId UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_SearchBatchId_Autopsy DEFAULT NEWID(),
                    SourceRoundId INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_SourceRoundId_Autopsy DEFAULT 0,
                    SourceRunId INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_SourceRunId_Autopsy DEFAULT 0,
                    ActualResultLine CHAR(15) NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_ActualResultLine_Autopsy DEFAULT '---------------',
                    CouponCount INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_CouponCount_Autopsy DEFAULT 0,
                    I15Min INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_I15Min_Autopsy DEFAULT 1,
                    I15Max INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_I15Max_Autopsy DEFAULT 20,
                    InitialTopCandidateLimit INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_InitialTopCandidateLimit_Autopsy DEFAULT 3200000,
                    DiversePrePoolLimit INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_DiversePrePoolLimit_Autopsy DEFAULT 750000,
                    ApiBudgetMultiplier INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_ApiBudgetMultiplier_Autopsy DEFAULT 1000,
                    ApiConcurrency INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_ApiConcurrency_Autopsy DEFAULT 6,
                    MinHammingDistance INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_MinHammingDistance_Autopsy DEFAULT 3,
                    MinHammingDistanceFinal INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_MinHammingDistanceFinal_Autopsy DEFAULT 2,
                    MonteCarloScenarioCount INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_MonteCarloScenarioCount_Autopsy DEFAULT 50000,
                    ThirdChoiceMinRatio FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_ThirdChoiceMinRatio_Autopsy DEFAULT 0,
                    ProbabilityUniformBlend FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_ProbabilityUniformBlend_Autopsy DEFAULT 0,
                    PatternScoreWeight FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_PatternScoreWeight_Autopsy DEFAULT 0,
                    WinnerPatternWeight FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_WinnerPatternWeight_Autopsy DEFAULT 0.45,
                    RecentPatternWeight FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_RecentPatternWeight_Autopsy DEFAULT 0.20,
                    PreviousWeekPatternWeight FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_PreviousWeekPatternWeight_Autopsy DEFAULT 0.12,
                    SurpriseBalanceWeight FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_SurpriseBalanceWeight_Autopsy DEFAULT 0.30,
                    BestHitCount INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_BestHitCount_Autopsy DEFAULT 0,
                    AverageHitCount FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_AverageHitCount_Autopsy DEFAULT 0,
                    Hit15Count INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_Hit15Count_Autopsy DEFAULT 0,
                    Hit14Count INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_Hit14Count_Autopsy DEFAULT 0,
                    Hit13Count INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_Hit13Count_Autopsy DEFAULT 0,
                    Hit12Count INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_Hit12Count_Autopsy DEFAULT 0,
                    CostAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_CostAmount DEFAULT 0,
                    GrossPrizeAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_GrossPrizeAmount DEFAULT 0,
                    NetProfitAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_NetProfitAmount DEFAULT 0,
                    Roi FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_Roi DEFAULT 0,
                    FoundExact BIT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_FoundExact_Autopsy DEFAULT 0,
                    Notes NVARCHAR(500) NULL,
                    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_CreatedAt DEFAULT SYSDATETIME()
                );
            END;

            IF OBJECT_ID('dbo.CounterfactualParameterAttempts', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.CounterfactualParameterAttempts
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CounterfactualParameterAttempts PRIMARY KEY,
                    SearchBatchId UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_SearchBatchId_Autopsy DEFAULT NEWID(),
                    SourceRoundId INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_SourceRoundId_Autopsy DEFAULT 0,
                    SourceRunId INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_SourceRunId_Autopsy DEFAULT 0,
                    ActualResultLine CHAR(15) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_ActualResultLine_Autopsy DEFAULT '---------------',
                    CouponCount INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_CouponCount_Autopsy DEFAULT 0,
                    ThirdChoiceMinRatio DECIMAL(10,4) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_ThirdChoiceMinRatio_Autopsy DEFAULT 0,
                    ProbabilityUniformBlend DECIMAL(10,4) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_ProbabilityUniformBlend_Autopsy DEFAULT 0,
                    PatternScoreWeight DECIMAL(10,4) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_PatternScoreWeight_Autopsy DEFAULT 0,
                    BestHitCount INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_BestHitCount_Autopsy DEFAULT 0,
                    AverageHitCount FLOAT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_AverageHitCount_Autopsy DEFAULT 0,
                    Hit15Count INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_Hit15Count_Autopsy DEFAULT 0,
                    Hit14Count INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_Hit14Count_Autopsy DEFAULT 0,
                    Hit13Count INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_Hit13Count_Autopsy DEFAULT 0,
                    Hit12Count INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_Hit12Count_Autopsy DEFAULT 0,
                    CostAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_CostAmount DEFAULT 0,
                    GrossPrizeAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_GrossPrizeAmount DEFAULT 0,
                    NetProfitAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_NetProfitAmount DEFAULT 0,
                    Roi FLOAT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_Roi DEFAULT 0,
                    FoundExact BIT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_FoundExact_Autopsy DEFAULT 0,
                    AttemptMode NVARCHAR(500) NULL,
                    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_CreatedAt DEFAULT SYSDATETIME()
                );
            END;

            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'I15Min') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD I15Min INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_I15Min_Alter_Autopsy DEFAULT 1 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'I15Max') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD I15Max INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_I15Max_Alter_Autopsy DEFAULT 20 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'InitialTopCandidateLimit') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD InitialTopCandidateLimit INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_InitialTopCandidateLimit_Alter_Autopsy DEFAULT 3200000 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'DiversePrePoolLimit') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD DiversePrePoolLimit INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_DiversePrePoolLimit_Alter_Autopsy DEFAULT 750000 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'ApiBudgetMultiplier') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD ApiBudgetMultiplier INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_ApiBudgetMultiplier_Alter_Autopsy DEFAULT 1000 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'ApiConcurrency') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD ApiConcurrency INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_ApiConcurrency_Alter_Autopsy DEFAULT 6 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'MinHammingDistance') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD MinHammingDistance INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_MinHammingDistance_Alter_Autopsy DEFAULT 3 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'MinHammingDistanceFinal') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD MinHammingDistanceFinal INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_MinHammingDistanceFinal_Alter_Autopsy DEFAULT 2 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'MonteCarloScenarioCount') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD MonteCarloScenarioCount INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_MonteCarloScenarioCount_Alter_Autopsy DEFAULT 50000 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'ThirdChoiceMinRatio') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD ThirdChoiceMinRatio FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_ThirdChoiceMinRatio_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'ProbabilityUniformBlend') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD ProbabilityUniformBlend FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_ProbabilityUniformBlend_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'PatternScoreWeight') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD PatternScoreWeight FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_PatternScoreWeight_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'WinnerPatternWeight') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD WinnerPatternWeight FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_WinnerPatternWeight_Alter_Autopsy DEFAULT 0.45 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'RecentPatternWeight') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD RecentPatternWeight FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_RecentPatternWeight_Alter_Autopsy DEFAULT 0.20 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'PreviousWeekPatternWeight') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD PreviousWeekPatternWeight FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_PreviousWeekPatternWeight_Alter_Autopsy DEFAULT 0.12 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'SurpriseBalanceWeight') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD SurpriseBalanceWeight FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_SurpriseBalanceWeight_Alter_Autopsy DEFAULT 0.30 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'BestHitCount') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD BestHitCount INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_BestHitCount_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'AverageHitCount') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD AverageHitCount FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_AverageHitCount_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'Hit15Count') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD Hit15Count INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_Hit15Count_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'Hit14Count') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD Hit14Count INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_Hit14Count_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'Hit13Count') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD Hit13Count INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_Hit13Count_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'Hit12Count') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD Hit12Count INT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_Hit12Count_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'CostAmount') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD CostAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_CostAmount_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'GrossPrizeAmount') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD GrossPrizeAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_GrossPrizeAmount_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'NetProfitAmount') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD NetProfitAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_NetProfitAmount_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'Roi') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD Roi FLOAT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_Roi_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.LearnedPredictionStrategies', 'FoundExact') IS NULL
                ALTER TABLE dbo.LearnedPredictionStrategies ADD FoundExact BIT NOT NULL CONSTRAINT DF_LearnedPredictionStrategies_FoundExact_Alter_Autopsy DEFAULT 0 WITH VALUES;

            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'ThirdChoiceMinRatio') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD ThirdChoiceMinRatio DECIMAL(10,4) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_ThirdChoiceMinRatio_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'ProbabilityUniformBlend') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD ProbabilityUniformBlend DECIMAL(10,4) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_ProbabilityUniformBlend_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'PatternScoreWeight') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD PatternScoreWeight DECIMAL(10,4) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_PatternScoreWeight_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'BestHitCount') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD BestHitCount INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_BestHitCount_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'AverageHitCount') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD AverageHitCount FLOAT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_AverageHitCount_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'Hit15Count') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD Hit15Count INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_Hit15Count_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'Hit14Count') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD Hit14Count INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_Hit14Count_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'Hit13Count') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD Hit13Count INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_Hit13Count_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'Hit12Count') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD Hit12Count INT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_Hit12Count_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'CostAmount') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD CostAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_CostAmount_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'GrossPrizeAmount') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD GrossPrizeAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_GrossPrizeAmount_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'NetProfitAmount') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD NetProfitAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_NetProfitAmount_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'Roi') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD Roi FLOAT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_Roi_Alter_Autopsy DEFAULT 0 WITH VALUES;
            IF COL_LENGTH('dbo.CounterfactualParameterAttempts', 'FoundExact') IS NULL
                ALTER TABLE dbo.CounterfactualParameterAttempts ADD FoundExact BIT NOT NULL CONSTRAINT DF_CounterfactualParameterAttempts_FoundExact_Alter_Autopsy DEFAULT 0 WITH VALUES;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Autopsy_Learned_Round_Ranking' AND object_id = OBJECT_ID('dbo.LearnedPredictionStrategies'))
                CREATE INDEX IX_Autopsy_Learned_Round_Ranking
                    ON dbo.LearnedPredictionStrategies (SourceRoundId, CouponCount, FoundExact, BestHitCount)
                    INCLUDE (ThirdChoiceMinRatio, ProbabilityUniformBlend, PatternScoreWeight, NetProfitAmount, Roi);

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Autopsy_Attempts_Round_Ranking' AND object_id = OBJECT_ID('dbo.CounterfactualParameterAttempts'))
                CREATE INDEX IX_Autopsy_Attempts_Round_Ranking
                    ON dbo.CounterfactualParameterAttempts (SourceRoundId, CouponCount, FoundExact, BestHitCount)
                    INCLUDE (ThirdChoiceMinRatio, ProbabilityUniformBlend, PatternScoreWeight, NetProfitAmount, Roi);

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Autopsy_Payouts_Round_Hit' AND object_id = OBJECT_ID('dbo.HistoricalResultPayouts'))
                CREATE INDEX IX_Autopsy_Payouts_Round_Hit ON dbo.HistoricalResultPayouts (RoundId, HitCount);

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Autopsy_PredictionRunModelInfo_RunId' AND object_id = OBJECT_ID('dbo.PredictionRunModelInfo'))
                CREATE INDEX IX_Autopsy_PredictionRunModelInfo_RunId ON dbo.PredictionRunModelInfo (RunId);
            """,
            connection);
        command.CommandTimeout = 180;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<T> ExecuteWithFallbackAsync<T>(
        IReadOnlyList<QueryPlan> plans,
        Func<QueryPlan, Task<T>> operation,
        List<string> warnings,
        Func<T> fallback)
    {
        for (var i = 0; i < plans.Count; i++)
        {
            var plan = plans[i];
            try
            {
                return await operation(plan);
            }
            catch (Exception ex) when (IsTimeoutLike(ex) && i < plans.Count - 1)
            {
                warnings.Add($"Sorgu timeout aldi; {plan.Name} plani yerine daha hafif plan deneniyor.");
            }
            catch (Exception ex) when (IsTimeoutLike(ex))
            {
                warnings.Add($"Sorgu timeout aldi; degraded response donduruldu. Son plan: {plan.Name}.");
                return fallback();
            }
        }

        return fallback();
    }

    private static bool IsTimeoutLike(Exception ex)
    {
        return ex is TimeoutException ||
               ex is SqlException { Number: -2 } ||
               ex.InnerException != null && IsTimeoutLike(ex.InnerException);
    }

    private static int NormalizeMaxColumn(int maxColumnCount)
    {
        return maxColumnCount <= 0 ? DefaultMaxColumnCount : Math.Min(maxColumnCount, DefaultMaxColumnCount);
    }

    private sealed record QueryPlan(string Name, int TimeoutSeconds, int SampleModulo, int Limit);

    private sealed record SummaryTotals(
        int TotalAttempts,
        int Exact15Count,
        int Hit14PlusCount,
        int PositiveRoiCount);

    private sealed record AutopsyDataRow(
        string SourceName,
        int RoundId,
        string? RoundName,
        int? SourceRunId,
        string? ResultPattern,
        int ColumnCount,
        decimal? ThirdChoiceMinRatio,
        decimal? ProbabilityUniformBlend,
        decimal? PatternScoreWeight,
        int I15Min,
        int I15Max,
        int InitialTopCandidateLimit,
        int DiversePrePoolLimit,
        int ApiBudgetMultiplier,
        int ApiConcurrency,
        int MinHammingDistance,
        int MinHammingDistanceFinal,
        int MonteCarloScenarioCount,
        decimal WinnerPatternWeight,
        decimal RecentPatternWeight,
        decimal PreviousWeekPatternWeight,
        decimal SurpriseBalanceWeight,
        int CorrectCount,
        double AverageHitCount,
        int Hit15Count,
        int Hit14Count,
        int Hit13Count,
        int Hit12Count,
        decimal Cost,
        decimal GrossPrize,
        decimal NetProfit,
        double ROI,
        bool FoundExact,
        string? Notes,
        DateTime CreatedAt);
}
