namespace SporTotoFomApp.Api.Services;

public static class PredictionRunLiveCalculator
{
    public static PredictionRunLiveSummary? Calculate(
        IReadOnlyList<string> predictionLines,
        RoundLiveStatus? liveStatus)
    {
        if (predictionLines.Count == 0 || liveStatus == null)
        {
            return null;
        }

        var resultsByOrder = liveStatus.Matches
            .Where(x => x.ResultSymbol is "1" or "X" or "2")
            .ToDictionary(x => x.MatchOrder, x => x.ResultSymbol![0]);
        if (resultsByOrder.Count == 0)
        {
            return null;
        }

        var hitCounts = predictionLines
            .Select(line => resultsByOrder.Count(result =>
                result.Key > 0 &&
                result.Key <= line.Length &&
                char.ToUpperInvariant(line[result.Key - 1]) == result.Value))
            .ToList();
        var bestHitCount = hitCounts.Max();

        return new PredictionRunLiveSummary(
            bestHitCount,
            resultsByOrder.Count,
            hitCounts.Count(x => x == bestHitCount));
    }
}

public sealed record PredictionRunLiveSummary(
    int BestHitCount,
    int EvaluatedMatchCount,
    int LeaderCount);
