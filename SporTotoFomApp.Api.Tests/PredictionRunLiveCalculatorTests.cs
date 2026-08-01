using SporTotoFomApp.Api.Services;
using Xunit;

namespace SporTotoFomApp.Api.Tests;

public sealed class PredictionRunLiveCalculatorTests
{
    [Fact]
    public void Calculate_UsesOnlyMatchesWithKnownLiveResult()
    {
        var liveStatus = new RoundLiveStatus(
            1517,
            DateTimeOffset.UtcNow,
            [
                new RoundLiveMatch(1, null, null, null, null, false, false),
                new RoundLiveMatch(2, null, 0, 1, "2", false, true)
            ]);

        var result = PredictionRunLiveCalculator.Calculate(
            ["12X", "22X", "11X"],
            liveStatus);

        Assert.NotNull(result);
        Assert.Equal(1, result.EvaluatedMatchCount);
        Assert.Equal(1, result.BestHitCount);
        Assert.Equal(2, result.LeaderCount);
    }
}
