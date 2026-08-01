using System.Net;
using System.Text;
using SporTotoFomApp.Api.Services;
using Xunit;

namespace SporTotoFomApp.Api.Tests;

public sealed class NesineResultServiceTests
{
    [Fact]
    public async Task GetProgramResultAsync_ParsesLiveAndOfficialMatchesWithoutCookies()
    {
        const string json =
            """
            {
              "sc": 200,
              "d": {
                "programResultList": [
                  {
                    "number": 1,
                    "result": "",
                    "homeScore": "2",
                    "awayScore": "1",
                    "isOfficial": false
                  },
                  {
                    "number": 2,
                    "result": "0",
                    "score": "1-1",
                    "homeScore": null,
                    "awayScore": null,
                    "isOfficial": true
                  }
                ]
              }
            }
            """;
        var handler = new JsonHandler(json);
        var service = new NesineResultService(new HttpClient(handler));

        var result = await service.GetProgramResultAsync(344);

        Assert.NotNull(result);
        Assert.Equal(2, result.Matches.Count);
        Assert.Equal("1", result.Matches[0].ResultSymbol);
        Assert.True(result.Matches[0].HasStarted);
        Assert.False(result.Matches[0].IsOfficial);
        Assert.Equal("X", result.Matches[1].ResultSymbol);
        Assert.Equal(1, result.Matches[1].HomeScore);
        Assert.Equal(1, result.Matches[1].AwayScore);
        Assert.True(result.Matches[1].IsOfficial);
        Assert.False(handler.RequestHadCookie);
    }

    [Fact]
    public void Merge_PrefersNesineScoreAndKeepsSportTotoSchedule()
    {
        var sportToto = new RoundLiveStatus(
            1517,
            DateTimeOffset.UtcNow.AddSeconds(-5),
            [
                new RoundLiveMatch(1, new DateTime(2026, 6, 12, 22, 0, 0), 0, 0, "X", false, true),
                new RoundLiveMatch(2, new DateTime(2026, 6, 13, 4, 0, 0), null, null, null, false, false)
            ]);
        var nesine = new NesineProgramResult(
            344,
            DateTimeOffset.UtcNow,
            [new NesineMatchResult(1, 2, 1, "1", false, true)]);

        var result = PredictionLiveStatusMerger.Merge(1517, sportToto, nesine);

        Assert.NotNull(result);
        Assert.Equal(2, result.Matches[0].HomeScore);
        Assert.Equal(1, result.Matches[0].AwayScore);
        Assert.Equal("1", result.Matches[0].ResultSymbol);
        Assert.False(result.Matches[0].IsCompleted);
        Assert.Equal(new DateTime(2026, 6, 12, 22, 0, 0), result.Matches[0].MatchDate);
        Assert.False(result.Matches[1].HasStarted);
    }

    private sealed class JsonHandler : HttpMessageHandler
    {
        private readonly string _json;

        public JsonHandler(string json)
        {
            _json = json;
        }

        public bool RequestHadCookie { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestHadCookie = request.Headers.Contains("Cookie");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_json, Encoding.UTF8, "application/json")
            });
        }
    }
}
