namespace SporTotoFomApp.Api.Services;

public static class PredictionLiveStatusMerger
{
    public static RoundLiveStatus? Merge(
        int roundId,
        RoundLiveStatus? sportTotoStatus,
        NesineProgramResult? nesineStatus)
    {
        if (sportTotoStatus == null && nesineStatus == null)
        {
            return null;
        }

        var sportTotoMatches = sportTotoStatus?.Matches.ToDictionary(x => x.MatchOrder)
            ?? new Dictionary<int, RoundLiveMatch>();
        var nesineMatches = nesineStatus?.Matches.ToDictionary(x => x.MatchOrder)
            ?? new Dictionary<int, NesineMatchResult>();
        var matchOrders = sportTotoMatches.Keys
            .Concat(nesineMatches.Keys)
            .Distinct()
            .OrderBy(x => x);
        var matches = new List<RoundLiveMatch>();

        foreach (var matchOrder in matchOrders)
        {
            sportTotoMatches.TryGetValue(matchOrder, out var sportToto);
            nesineMatches.TryGetValue(matchOrder, out var nesine);
            var useNesineScore = nesine?.HomeScore != null && nesine.AwayScore != null;

            matches.Add(new RoundLiveMatch(
                matchOrder,
                sportToto?.MatchDate,
                useNesineScore ? nesine!.HomeScore : sportToto?.HomeScore,
                useNesineScore ? nesine!.AwayScore : sportToto?.AwayScore,
                nesine?.ResultSymbol ?? sportToto?.ResultSymbol,
                nesine?.IsOfficial == true || sportToto?.IsCompleted == true,
                nesine?.HasStarted == true || sportToto?.HasStarted == true,
                sportToto?.HomeTeamProviderId,
                sportToto?.AwayTeamProviderId));
        }

        var refreshedAt = new[]
        {
            sportTotoStatus?.RefreshedAt,
            nesineStatus?.RefreshedAt
        }
            .Where(x => x.HasValue)
            .Max() ?? DateTimeOffset.Now;

        return new RoundLiveStatus(roundId, refreshedAt, matches);
    }
}
