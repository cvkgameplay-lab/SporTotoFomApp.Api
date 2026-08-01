using SporTotoFomApp.Api.Models;

namespace SporTotoFomApp.Api.Services;

public sealed class PortfolioOptimizationService
{
    private const int MatchCount = 15;
    private const decimal DefaultMaxCost = 1000m;
    private const decimal DefaultUnitCost = 10m;
    private readonly CoverageGenerationService _coverageGenerationService;

    public PortfolioOptimizationService(CoverageGenerationService coverageGenerationService)
    {
        _coverageGenerationService = coverageGenerationService;
    }

    public PortfolioOptimizeResponseDto Optimize(
        PortfolioOptimizeRequestDto request,
        SubscriptionSnapshot subscription)
    {
        var unitCost = request.UnitCost is > 0 ? request.UnitCost.Value : DefaultUnitCost;
        var maxCost = request.MaxCost is > 0 ? request.MaxCost.Value : DefaultMaxCost;
        var maxColumnsByCost = Math.Max(1, (int)Math.Floor(maxCost / unitCost));
        var requestedMaxColumns = request.MaxColumns is > 0 ? request.MaxColumns.Value : 100;
        var maxColumns = Math.Min(
            Math.Min(requestedMaxColumns, subscription.Limits.MaxPortfolioColumns),
            maxColumnsByCost);
        var probabilityWeight = Math.Clamp(request.ProbabilityWeight ?? 1.0, 0.0, 3.0);
        var diversityWeight = Math.Clamp(request.DiversityWeight ?? 0.35, 0.0, 3.0);
        var candidates = BuildCandidates(request, maxColumns);
        var selected = SelectPortfolio(candidates, maxColumns, probabilityWeight, diversityWeight);
        var lines = selected.Select(x => x.Line).ToList();
        var distribution = CoverageGenerationService.BuildDistribution(lines);
        var riskSummary = BuildRiskSummary(lines, distribution);
        var warnings = BuildWarnings(candidates.Count, selected.Count, maxColumns, riskSummary);

        return new PortfolioOptimizeResponseDto(
            request.RoundId,
            candidates.Count,
            selected.Count,
            unitCost,
            selected.Count * unitCost,
            selected.Select((x, index) => new CouponLineDto(index + 1, x.Line, x.Score)).ToList(),
            distribution,
            riskSummary,
            warnings,
            SportotoProMaxText.Disclaimer);
    }

    private IReadOnlyList<GeneratedCoupon> BuildCandidates(
        PortfolioOptimizeRequestDto request,
        int maxColumns)
    {
        if (request.CandidateCoupons is { Count: > 0 })
        {
            return request.CandidateCoupons
                .Select(x => new GeneratedCoupon(NormalizeCouponLine(x.Line), x.Score ?? 1.0))
                .Where(x => x.Line.Length == MatchCount)
                .GroupBy(x => x.Line, StringComparer.Ordinal)
                .Select(x => x.OrderByDescending(y => y.Score).First())
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.Line, StringComparer.Ordinal)
                .ToList();
        }

        if (request.Selections is { Count: > 0 })
        {
            return _coverageGenerationService.BuildCandidates(
                request.Selections,
                request.Probabilities,
                Math.Max(maxColumns * 250, maxColumns));
        }

        throw new ArgumentException("Portfoy optimizasyonu icin aday kuponlar veya 15 mac secimi gonderilmelidir.");
    }

    private static List<GeneratedCoupon> SelectPortfolio(
        IReadOnlyList<GeneratedCoupon> candidates,
        int maxColumns,
        double probabilityWeight,
        double diversityWeight)
    {
        var selected = new List<GeneratedCoupon>(maxColumns);
        foreach (var candidate in candidates)
        {
            var diversityScore = selected.Count == 0
                ? MatchCount
                : selected.Average(x => HammingDistance(candidate.Line, x.Line));
            var adjustedScore = candidate.Score * probabilityWeight + diversityScore * diversityWeight;
            selected.Add(candidate with { Score = adjustedScore });

            selected = selected
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.Line, StringComparer.Ordinal)
                .Take(maxColumns)
                .ToList();
        }

        return selected
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Line, StringComparer.Ordinal)
            .ToList();
    }

    private static PortfolioRiskSummaryDto BuildRiskSummary(
        IReadOnlyList<string> lines,
        IReadOnlyList<SymbolDistributionDto> distribution)
    {
        var distances = new List<int>();
        for (var i = 0; i < lines.Count; i++)
        {
            for (var j = i + 1; j < lines.Count; j++)
            {
                distances.Add(HammingDistance(lines[i], lines[j]));
            }
        }

        var maxSingleSymbolRatio = distribution.Count == 0
            ? 0
            : distribution.Max(x => Math.Max(x.Ratio1, Math.Max(x.RatioX, x.Ratio2)));
        var warnings = distribution
            .Where(x => Math.Max(x.Ratio1, Math.Max(x.RatioX, x.Ratio2)) >= 0.80)
            .Select(x => $"{x.MatchOrder}. macta tek sembol yogunlugu yuksek.")
            .ToList();

        return new PortfolioRiskSummaryDto(
            distances.Count == 0 ? 0 : distances.Average(),
            maxSingleSymbolRatio,
            warnings);
    }

    private static IReadOnlyList<string> BuildWarnings(
        int candidateCount,
        int selectedCount,
        int maxColumns,
        PortfolioRiskSummaryDto riskSummary)
    {
        var warnings = new List<string>();
        if (candidateCount > selectedCount)
        {
            warnings.Add($"{candidateCount} aday kupon icinden {selectedCount} kolonluk analiz portfoyu secildi.");
        }

        if (selectedCount >= maxColumns)
        {
            warnings.Add($"Portfoy kolon limiti {maxColumns} olarak uygulandi.");
        }

        warnings.AddRange(riskSummary.ConcentrationWarnings);
        return warnings;
    }

    private static string NormalizeCouponLine(string line)
    {
        var normalized = new string(line
            .Where(c => !char.IsWhiteSpace(c))
            .Select(char.ToUpperInvariant)
            .ToArray());

        if (normalized.Length != MatchCount || normalized.Any(c => c is not ('1' or 'X' or '2')))
        {
            throw new ArgumentException("Kupon satirlari 15 karakterden olusmali ve yalnizca 1, X, 2 sembollerini icermelidir.");
        }

        return normalized;
    }

    private static int HammingDistance(string left, string right)
    {
        var count = 0;
        for (var i = 0; i < Math.Min(left.Length, right.Length); i++)
        {
            if (left[i] != right[i])
            {
                count++;
            }
        }

        return count;
    }
}
