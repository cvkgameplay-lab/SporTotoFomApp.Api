using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SporTotoFomApp.Api.Data;
using SporTotoFomApp.Api.Models;
using SporTotoFomApp.Api.Services;
using System.Net;
using System.Net.Http.Headers;
using Xunit;

namespace SporTotoFomApp.Api.Tests;

public sealed class TeamLogoTests
{
    [Fact]
    public void CurrentRoundMapper_UsesProviderTeamIdsInsteadOfNames()
    {
        var round = new CurrentRoundInfo(
            1,
            "Round",
            2026,
            1,
            [
                new CurrentRoundMatch(1, "Same", "Same", null, null, null, null, 101, 202),
                new CurrentRoundMatch(2, "Same", "Same", null, null, null, null, 303, 404)
            ]);
        var logos = new Dictionary<int, string>
        {
            [101] = "/team-logos/101.png",
            [202] = "/team-logos/202.png",
            [303] = "/team-logos/303.png",
            [404] = "/team-logos/404.png"
        };

        var dto = round.ToDto(logos);

        Assert.Equal("/team-logos/101.png", dto.Matches[0].HomeTeamLogoUrl);
        Assert.Equal("/team-logos/202.png", dto.Matches[0].AwayTeamLogoUrl);
        Assert.Equal("/team-logos/303.png", dto.Matches[1].HomeTeamLogoUrl);
        Assert.Equal("/team-logos/404.png", dto.Matches[1].AwayTeamLogoUrl);
    }

    [Fact]
    public void PredictionDtos_UseProviderTeamIdsAndReturnNullWhenLogoIsMissing()
    {
        var matrixItem = new PredictionRunMatchMatrixItem(
            1,
            "Home",
            "Away",
            null,
            null,
            null,
            1,
            1,
            1,
            HomeTeamProviderId: 101,
            AwayTeamProviderId: 202);
        var detail = new PredictionRunDetail(
            new PredictionRunHeader(1, 1, 1, null, DateTime.UtcNow),
            null,
            [],
            [matrixItem],
            null);
        var currentRound = new CurrentRoundInfo(
            1,
            "Round",
            2026,
            1,
            [new CurrentRoundMatch(1, "Home", "Away", null, null, null, null, 101, 202)]);
        var insight = new CurrentPredictionInsight(
            currentRound,
            new PredictionInsight(
                [],
                [new MatchInsight(1, new SymbolProbabilities(0.4, 0.3, 0.3), 0, 0, 0, 0, [], [])],
                new PayoutInsight(1, 1, 0, "test")));
        var logos = new Dictionary<int, string>
        {
            [101] = "/team-logos/101.png"
        };

        var runDto = detail.ToDto(logos);
        var insightDto = insight.ToDto(logos);

        Assert.Equal("/team-logos/101.png", runDto.MatchMatrix[0].HomeTeamLogoUrl);
        Assert.Null(runDto.MatchMatrix[0].AwayTeamLogoUrl);
        Assert.Equal("/team-logos/101.png", insightDto.Matches[0].HomeTeamLogoUrl);
        Assert.Null(insightDto.Matches[0].AwayTeamLogoUrl);
    }

    [Fact]
    public async Task Resolver_CachesLicensedSourceAndReusesLocalFile()
    {
        var cacheRoot = Path.Combine(Path.GetTempPath(), $"team-logo-tests-{Guid.NewGuid():N}");
        var handler = new CountingHandler();
        var options = Options.Create(new TeamLogoOptions
        {
            CacheDirectory = "logos",
            RequestPath = "/team-logos",
            SourceUrlTemplate = "https://licensed.example/teams/{providerTeamId}.png",
            LicenseConfirmed = true
        });
        var environment = new TestWebHostEnvironment { ContentRootPath = cacheRoot };
        var service = new TeamLogoService(
            new HttpClient(handler),
            options,
            environment,
            new HttpContextAccessor(),
            NullLogger<TeamLogoService>.Instance);

        try
        {
            var first = await service.ResolveAsync([101]);
            var second = await service.ResolveAsync([101]);

            Assert.Equal("/team-logos/101.png", first[101]);
            Assert.Equal("/team-logos/101.png", second[101]);
            Assert.Equal(1, handler.RequestCount);
            Assert.True(File.Exists(Path.Combine(cacheRoot, "logos", "101.png")));
        }
        finally
        {
            if (Directory.Exists(cacheRoot))
            {
                Directory.Delete(cacheRoot, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Resolver_DoesNotHotlinkWithoutLicenseConfirmation()
    {
        var cacheRoot = Path.Combine(Path.GetTempPath(), $"team-logo-tests-{Guid.NewGuid():N}");
        var handler = new CountingHandler();
        var options = Options.Create(new TeamLogoOptions
        {
            CacheDirectory = "logos",
            SourceUrlTemplate = "https://unlicensed.example/teams/{providerTeamId}.png",
            LicenseConfirmed = false
        });
        var service = new TeamLogoService(
            new HttpClient(handler),
            options,
            new TestWebHostEnvironment { ContentRootPath = cacheRoot },
            new HttpContextAccessor(),
            NullLogger<TeamLogoService>.Instance);

        try
        {
            var result = await service.ResolveAsync([101]);

            Assert.Empty(result);
            Assert.Equal(0, handler.RequestCount);
        }
        finally
        {
            if (Directory.Exists(cacheRoot))
            {
                Directory.Delete(cacheRoot, recursive: true);
            }
        }
    }

    private sealed class CountingHandler : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            var content = new ByteArrayContent([137, 80, 78, 71]);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = content
            });
        }
    }

    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = string.Empty;
        public string EnvironmentName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
