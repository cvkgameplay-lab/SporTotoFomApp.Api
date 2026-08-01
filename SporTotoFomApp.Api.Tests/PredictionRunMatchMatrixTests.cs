using Microsoft.OpenApi.Models;
using SporTotoFomApp.Api.Data;
using SporTotoFomApp.Api.Models;
using SporTotoFomApp.Api.Services;
using Swashbuckle.AspNetCore.SwaggerGen;
using System.Text.Json;
using Xunit;

namespace SporTotoFomApp.Api.Tests;

public sealed class PredictionRunMatchMatrixTests
{
    [Fact]
    public void AttachMatchScores_AddsScoresForCompletedMatch()
    {
        var matrix = new[] { CreateMatrixItem(matchOrder: 1) };
        var metadata = new Dictionary<int, MatchMetadata>
        {
            [1] = new(2, 1, 101, 202)
        };

        var result = PredictionRepository.AttachMatchMetadata(matrix, metadata);

        Assert.Equal(2, result[0].HomeScore);
        Assert.Equal(1, result[0].AwayScore);
        Assert.Equal(101, result[0].HomeTeamProviderId);
        Assert.Equal(202, result[0].AwayTeamProviderId);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(2, null)]
    [InlineData(null, 1)]
    public void AttachMatchScores_ReturnsNullScoresForIncompleteMatch(
        int? homeScore,
        int? awayScore)
    {
        var matrix = new[] { CreateMatrixItem(matchOrder: 1) };
        var metadata = new Dictionary<int, MatchMetadata>
        {
            [1] = new(homeScore, awayScore, 101, 202)
        };

        var result = PredictionRepository.AttachMatchMetadata(matrix, metadata);

        Assert.Null(result[0].HomeScore);
        Assert.Null(result[0].AwayScore);
        Assert.Equal(101, result[0].HomeTeamProviderId);
        Assert.Equal(202, result[0].AwayTeamProviderId);
    }

    [Fact]
    public void SwaggerSchema_ExposesNullableIntegerScoreFields()
    {
        var generator = new SchemaGenerator(
            new SchemaGeneratorOptions(),
            new JsonSerializerDataContractResolver(
                new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var repository = new SchemaRepository();

        generator.GenerateSchema(typeof(PredictionRunMatchMatrixDto), repository);

        var schema = repository.Schemas[nameof(PredictionRunMatchMatrixDto)];
        AssertNullableInteger(schema.Properties["homeScore"]);
        AssertNullableInteger(schema.Properties["awayScore"]);
        AssertNullableString(schema.Properties["homeTeamLogoUrl"]);
        AssertNullableString(schema.Properties["awayTeamLogoUrl"]);

        generator.GenerateSchema(typeof(CurrentRoundMatchDto), repository);
        var currentRoundSchema = repository.Schemas[nameof(CurrentRoundMatchDto)];
        AssertNullableString(currentRoundSchema.Properties["homeTeamLogoUrl"]);
        AssertNullableString(currentRoundSchema.Properties["awayTeamLogoUrl"]);

        generator.GenerateSchema(typeof(MatchInsightDto), repository);
        var insightSchema = repository.Schemas[nameof(MatchInsightDto)];
        AssertNullableString(insightSchema.Properties["homeTeamLogoUrl"]);
        AssertNullableString(insightSchema.Properties["awayTeamLogoUrl"]);
    }

    [Fact]
    public void PredictionRunMapper_ExposesLiveScoresAndCurrentResultLine()
    {
        var detail = new PredictionRunDetail(
            new PredictionRunHeader(1, 10, 2, null, DateTime.UtcNow),
            null,
            [],
            [CreateMatrixItem(1), CreateMatrixItem(2), CreateMatrixItem(3)],
            null);
        var liveStatus = new RoundLiveStatus(
            1517,
            DateTimeOffset.UtcNow,
            [
                new RoundLiveMatch(1, DateTime.UtcNow, 2, 1, "1", false, true),
                new RoundLiveMatch(2, DateTime.UtcNow, 0, 0, "X", true, true),
                new RoundLiveMatch(3, DateTime.UtcNow.AddHours(1), null, null, null, false, false)
            ]);

        var dto = detail.ToDto(liveStatus: liveStatus);

        Assert.Equal("1X-", dto.LiveStatus?.CurrentResultLine);
        Assert.Equal(1, dto.LiveStatus?.CompletedMatchCount);
        Assert.Equal(1, dto.LiveStatus?.InProgressMatchCount);
        Assert.Equal(1, dto.LiveStatus?.NotStartedMatchCount);
        Assert.Equal("live", dto.MatchMatrix[0].MatchStatus);
        Assert.Equal(2, dto.MatchMatrix[0].HomeScore);
        Assert.False(dto.MatchMatrix[0].IsResultFinal);
        Assert.Equal("completed", dto.MatchMatrix[1].MatchStatus);
        Assert.True(dto.MatchMatrix[1].IsResultFinal);
        Assert.Equal("scheduled", dto.MatchMatrix[2].MatchStatus);
    }

    private static PredictionRunMatchMatrixItem CreateMatrixItem(int matchOrder)
    {
        return new PredictionRunMatchMatrixItem(
            matchOrder,
            "Home",
            "Away",
            0.4,
            0.3,
            0.3,
            1,
            1,
            1);
    }

    private static void AssertNullableInteger(OpenApiSchema schema)
    {
        Assert.Equal("integer", schema.Type);
        Assert.True(schema.Nullable);
    }

    private static void AssertNullableString(OpenApiSchema schema)
    {
        Assert.Equal("string", schema.Type);
        Assert.True(schema.Nullable);
    }
}
