using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SporTotoFomApp.Api.Services;

public sealed class NesineResultService
{
    private const string ResultUrl = "https://st.nesine.com/v1/Result?pno=";
    private readonly HttpClient _httpClient;

    public NesineResultService(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("accept", "application/json, text/plain, */*");
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("origin", "https://www.nesine.com");
        _httpClient.DefaultRequestHeaders.Referrer = new Uri("https://www.nesine.com/");
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("platformid", "1");
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("x-requested-with", "XMLHttpRequest");
        if (!_httpClient.DefaultRequestHeaders.UserAgent.Any())
        {
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 SporTotoFormApp/2.0");
        }
    }

    public async Task<NesineProgramResult?> GetProgramResultAsync(
        int programNo,
        CancellationToken cancellationToken = default)
    {
        if (programNo <= 0)
        {
            return null;
        }

        try
        {
            using var response = await _httpClient.GetAsync(ResultUrl + programNo, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(content))
            {
                return null;
            }

            var raw = JsonSerializer.Deserialize<NesineResultResponse>(content, JsonOptions);
            if (raw?.StatusCode != 200 || raw.Data == null)
            {
                return null;
            }

            var matches = raw.Data.ProgramResultList
                .Where(x => x.Number is >= 1 and <= 15)
                .Select(ToMatchResult)
                .ToList();

            return new NesineProgramResult(programNo, DateTimeOffset.Now, matches);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private static NesineMatchResult ToMatchResult(NesineResultItem item)
    {
        var homeScore = ParseScore(item.HomeScore);
        var awayScore = ParseScore(item.AwayScore);
        if ((!homeScore.HasValue || !awayScore.HasValue) &&
            TryParseScoreLine(item.Score, out var scoreLine))
        {
            homeScore = scoreLine.HomeScore;
            awayScore = scoreLine.AwayScore;
        }

        var resultSymbol = NormalizeResult(item.Result) ?? ToScoreResult(homeScore, awayScore);
        var hasStarted = homeScore.HasValue || awayScore.HasValue || resultSymbol != null;

        return new NesineMatchResult(
            item.Number,
            homeScore,
            awayScore,
            resultSymbol,
            item.IsOfficial,
            hasStarted);
    }

    private static int? ParseScore(string? value)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var score)
            ? score
            : null;
    }

    private static string? NormalizeResult(string? value)
    {
        var result = value?.Trim().ToUpperInvariant();
        return result switch
        {
            "0" => "X",
            "1" or "X" or "2" => result,
            _ => null
        };
    }

    private static bool TryParseScoreLine(
        string? value,
        out (int HomeScore, int AwayScore) score)
    {
        score = default;
        var parts = value?.Split('-', StringSplitOptions.TrimEntries);
        if (parts?.Length != 2 ||
            !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var homeScore) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var awayScore))
        {
            return false;
        }

        score = (homeScore, awayScore);
        return true;
    }

    private static string? ToScoreResult(int? homeScore, int? awayScore)
    {
        if (!homeScore.HasValue || !awayScore.HasValue)
        {
            return null;
        }

        return homeScore.Value == awayScore.Value
            ? "X"
            : homeScore.Value > awayScore.Value ? "1" : "2";
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed class NesineResultResponse
    {
        [JsonPropertyName("sc")]
        public int StatusCode { get; init; }

        [JsonPropertyName("d")]
        public NesineResultData? Data { get; init; }
    }

    private sealed class NesineResultData
    {
        [JsonPropertyName("programResultList")]
        public List<NesineResultItem> ProgramResultList { get; init; } = [];
    }

    private sealed class NesineResultItem
    {
        [JsonPropertyName("number")]
        public int Number { get; init; }

        [JsonPropertyName("result")]
        public string? Result { get; init; }

        [JsonPropertyName("homeScore")]
        public string? HomeScore { get; init; }

        [JsonPropertyName("awayScore")]
        public string? AwayScore { get; init; }

        [JsonPropertyName("score")]
        public string? Score { get; init; }

        [JsonPropertyName("isOfficial")]
        public bool IsOfficial { get; init; }
    }
}

public sealed record NesineProgramResult(
    int ProgramNo,
    DateTimeOffset RefreshedAt,
    IReadOnlyList<NesineMatchResult> Matches);

public sealed record NesineMatchResult(
    int MatchOrder,
    int? HomeScore,
    int? AwayScore,
    string? ResultSymbol,
    bool IsOfficial,
    bool HasStarted);
