using SporTotoFomApp.Api.Models;

namespace SporTotoFomApp.Api.Services;

public sealed class CoverageGenerationService
{
    private const int MatchCount = 15;
    private const int DefaultMaxColumns = 100;
    private const decimal DefaultMaxCost = 1000m;
    private const decimal DefaultUnitCost = 10m;
    private static readonly string[] SymbolOrder = ["1", "X", "2"];

    public CoverageGenerateResponseDto Generate(
        CoverageGenerateRequestDto request,
        SubscriptionSnapshot subscription)
    {
        var target = NormalizeCoverageTarget(request.CoverageTarget);
        var maxColumns = NormalizeColumnLimit(request.MaxColumns, subscription.Limits.MaxCoverageColumns);
        var unitCost = request.UnitCost is > 0 ? request.UnitCost.Value : DefaultUnitCost;
        var maxCost = request.MaxCost is > 0 ? request.MaxCost.Value : DefaultMaxCost;
        maxColumns = Math.Min(maxColumns, Math.Max(1, (int)Math.Floor(maxCost / unitCost)));

        var normalizedSelections = NormalizeSelections(request.Selections);
        var rawColumnCount = CalculateRawColumnCount(normalizedSelections);
        var probabilities = NormalizeProbabilities(request.Probabilities);
        var candidateCount = Math.Min((int)Math.Min(rawColumnCount, 20000), Math.Max(maxColumns * 150, maxColumns));
        var candidates = GenerateCandidates(normalizedSelections, rawColumnCount, candidateCount, probabilities);
        var selected = SelectCoupons(candidates, maxColumns, target);
        var distribution = BuildDistribution(selected.Select(x => x.Line).ToList());
        var warnings = BuildWarnings(rawColumnCount, selected.Count, distribution, maxColumns, maxCost, unitCost);

        return new CoverageGenerateResponseDto(
            request.RoundId,
            target,
            rawColumnCount,
            selected.Count,
            unitCost,
            selected.Count * unitCost,
            maxColumns,
            maxCost,
            selected.Select((x, index) => new CouponLineDto(index + 1, x.Line, x.Score)).ToList(),
            distribution,
            warnings,
            SportotoProMaxText.Disclaimer);
    }

    public IReadOnlyList<GeneratedCoupon> BuildCandidates(
        IReadOnlyList<CoverageSelectionDto> selections,
        IReadOnlyList<MatchProbabilityInputDto>? probabilities,
        int maxCandidateCount)
    {
        var normalizedSelections = NormalizeSelections(selections);
        var rawColumnCount = CalculateRawColumnCount(normalizedSelections);
        var normalizedProbabilities = NormalizeProbabilities(probabilities);
        return GenerateCandidates(
            normalizedSelections,
            rawColumnCount,
            Math.Min(maxCandidateCount, (int)Math.Min(rawColumnCount, 50000)),
            normalizedProbabilities);
    }

    public static IReadOnlyList<SymbolDistributionDto> BuildDistribution(IReadOnlyList<string> lines)
    {
        var result = new List<SymbolDistributionDto>(MatchCount);
        for (var i = 0; i < MatchCount; i++)
        {
            var count1 = lines.Count(x => x.Length > i && x[i] == '1');
            var countX = lines.Count(x => x.Length > i && x[i] == 'X');
            var count2 = lines.Count(x => x.Length > i && x[i] == '2');
            var total = Math.Max(count1 + countX + count2, 1);

            result.Add(new SymbolDistributionDto(
                i + 1,
                count1,
                countX,
                count2,
                count1 / (double)total,
                countX / (double)total,
                count2 / (double)total));
        }

        return result;
    }

    private static Dictionary<int, double[]> NormalizeProbabilities(
        IReadOnlyList<MatchProbabilityInputDto>? probabilities)
    {
        if (probabilities == null || probabilities.Count == 0)
        {
            return [];
        }

        return probabilities
            .Where(x => x.MatchOrder is >= 1 and <= MatchCount)
            .GroupBy(x => x.MatchOrder)
            .ToDictionary(
                x => x.Key,
                x =>
                {
                    var item = x.Last();
                    var one = Math.Max(item.One, 0.001);
                    var draw = Math.Max(item.Draw, 0.001);
                    var two = Math.Max(item.Two, 0.001);
                    var sum = one + draw + two;
                    return new[] { one / sum, draw / sum, two / sum };
                });
    }

    private static IReadOnlyList<IReadOnlyList<string>> NormalizeSelections(
        IReadOnlyList<CoverageSelectionDto> selections)
    {
        if (selections.Count != MatchCount)
        {
            throw new ArgumentException("15 mac icin secim gonderilmelidir.");
        }

        var result = new List<IReadOnlyList<string>>(MatchCount);
        foreach (var order in Enumerable.Range(1, MatchCount))
        {
            var selection = selections.FirstOrDefault(x => x.MatchOrder == order);
            if (selection == null)
            {
                throw new ArgumentException($"{order}. mac icin secim eksik.");
            }

            var symbols = selection.Symbols
                .Select(x => x.Trim().ToUpperInvariant())
                .Where(x => SymbolOrder.Contains(x))
                .Distinct()
                .OrderBy(x => Array.IndexOf(SymbolOrder, x))
                .ToList();

            if (symbols.Count == 0)
            {
                throw new ArgumentException($"{order}. mac icin en az bir sembol secilmelidir.");
            }

            result.Add(symbols);
        }

        return result;
    }

    private static long CalculateRawColumnCount(IReadOnlyList<IReadOnlyList<string>> selections)
    {
        var result = 1L;
        foreach (var selection in selections)
        {
            result *= selection.Count;
        }

        return result;
    }

    private static List<GeneratedCoupon> GenerateCandidates(
        IReadOnlyList<IReadOnlyList<string>> selections,
        long rawColumnCount,
        int candidateCount,
        IReadOnlyDictionary<int, double[]> probabilities)
    {
        var result = new List<GeneratedCoupon>(candidateCount);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var step = FindSamplingStep(rawColumnCount);

        for (var i = 0; i < candidateCount && seen.Count < candidateCount; i++)
        {
            var index = rawColumnCount <= candidateCount
                ? i
                : (i * step) % rawColumnCount;
            var line = BuildLineFromIndex(selections, index);
            if (seen.Add(line))
            {
                result.Add(new GeneratedCoupon(line, ScoreLine(line, probabilities)));
            }
        }

        return result
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Line, StringComparer.Ordinal)
            .ToList();
    }

    private static List<GeneratedCoupon> SelectCoupons(
        IReadOnlyList<GeneratedCoupon> candidates,
        int maxColumns,
        string target)
    {
        var selected = new List<GeneratedCoupon>(maxColumns);
        var diversityWeight = target == "14" ? 0.20 : 0.35;

        foreach (var candidate in candidates)
        {
            if (selected.Count == 0)
            {
                selected.Add(candidate);
            }
            else
            {
                var distance = selected.Min(x => HammingDistance(candidate.Line, x.Line));
                var adjustedScore = candidate.Score + distance * diversityWeight;
                selected.Add(candidate with { Score = adjustedScore });
            }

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

    private static string BuildLineFromIndex(
        IReadOnlyList<IReadOnlyList<string>> selections,
        long index)
    {
        Span<char> chars = stackalloc char[MatchCount];
        for (var matchIndex = 0; matchIndex < selections.Count; matchIndex++)
        {
            var symbols = selections[matchIndex];
            var symbolIndex = (int)(index % symbols.Count);
            chars[matchIndex] = symbols[symbolIndex][0];
            index /= symbols.Count;
        }

        return new string(chars);
    }

    private static double ScoreLine(
        string line,
        IReadOnlyDictionary<int, double[]> probabilities)
    {
        if (probabilities.Count == 0)
        {
            return 1.0;
        }

        var score = 0.0;
        for (var i = 0; i < line.Length; i++)
        {
            if (!probabilities.TryGetValue(i + 1, out var values))
            {
                score += Math.Log(1.0 / 3.0);
                continue;
            }

            var probability = line[i] switch
            {
                '1' => values[0],
                'X' => values[1],
                '2' => values[2],
                _ => 0.001
            };
            score += Math.Log(Math.Max(probability, 0.001));
        }

        return score;
    }

    private static IReadOnlyList<string> BuildWarnings(
        long rawColumnCount,
        int generatedColumnCount,
        IReadOnlyList<SymbolDistributionDto> distribution,
        int maxColumns,
        decimal maxCost,
        decimal unitCost)
    {
        var warnings = new List<string>();
        if (rawColumnCount > generatedColumnCount)
        {
            warnings.Add($"Ham kolon sayisi {rawColumnCount}; analiz portfoyu {generatedColumnCount} kolon ile sinirlandi.");
        }

        if (generatedColumnCount >= maxColumns)
        {
            warnings.Add($"Kolon limiti {maxColumns}; maliyet ust siniri {maxCost:0.##} TL ve kolon birim maliyeti {unitCost:0.##} TL olarak uygulandi.");
        }

        var concentrated = distribution
            .Where(x => Math.Max(x.Ratio1, Math.Max(x.RatioX, x.Ratio2)) >= 0.80)
            .Select(x => x.MatchOrder)
            .ToList();
        if (concentrated.Count > 0)
        {
            warnings.Add($"Sembol dagiliminda yogunlasma izlenen maclar: {string.Join(", ", concentrated)}.");
        }

        return warnings;
    }

    private static string NormalizeCoverageTarget(string? target)
    {
        return target?.Trim().ToLowerInvariant() switch
        {
            "14" or "coverage14" => "14",
            "balanced" or "dengeli" => "balanced",
            _ => "13"
        };
    }

    private static int NormalizeColumnLimit(int? requested, int subscriptionLimit)
    {
        var limit = requested is > 0 ? requested.Value : DefaultMaxColumns;
        return Math.Clamp(limit, 1, Math.Max(subscriptionLimit, 1));
    }

    private static long FindSamplingStep(long rawColumnCount)
    {
        if (rawColumnCount <= 2)
        {
            return 1;
        }

        var step = Math.Max(1, rawColumnCount / 997);
        while (GreatestCommonDivisor(step, rawColumnCount) != 1)
        {
            step++;
        }

        return step;
    }

    private static long GreatestCommonDivisor(long left, long right)
    {
        while (right != 0)
        {
            var temp = right;
            right = left % right;
            left = temp;
        }

        return Math.Abs(left);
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

public sealed record GeneratedCoupon(string Line, double Score);
