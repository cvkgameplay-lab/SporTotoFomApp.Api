using System.Security.Claims;
using SporTotoFomApp.Api.Models;

namespace SporTotoFomApp.Api.Services;

public sealed class SubscriptionAccessService
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IConfiguration _configuration;
    private readonly AuthTokenService _authTokenService;

    public SubscriptionAccessService(
        IHttpContextAccessor httpContextAccessor,
        IConfiguration configuration,
        AuthTokenService authTokenService)
    {
        _httpContextAccessor = httpContextAccessor;
        _configuration = configuration;
        _authTokenService = authTokenService;
    }

    public SubscriptionSnapshot GetCurrent()
    {
        var context = _httpContextAccessor.HttpContext;
        if (_authTokenService.TryValidate(FindBearerToken(context), out var authenticatedUser))
        {
            return new SubscriptionSnapshot(
                authenticatedUser.UserId.ToString(),
                true,
                authenticatedUser.Email,
                authenticatedUser.DisplayName,
                authenticatedUser.Tier,
                BuildFeatures(authenticatedUser.Tier),
                BuildLimits(authenticatedUser.Tier));
        }

        var user = context?.User;
        var userId = FindClaim(user, ClaimTypes.NameIdentifier, "sub", "user_id") ??
            FindHeader(context, "X-User-Id") ??
            "anonymous";
        var email = FindClaim(user, ClaimTypes.Email, "email") ??
            FindHeader(context, "X-User-Email");
        var displayName = FindClaim(user, ClaimTypes.Name, "name") ??
            FindHeader(context, "X-User-DisplayName");
        var configuredDefault = _configuration["SportotoProMax:DefaultSubscriptionTier"];
        var rawTier = FindClaim(user, "subscription_tier", "plan", "tier") ??
            FindHeader(context, "X-Subscription-Tier") ??
            configuredDefault ??
            "Free";
        var tier = NormalizeTier(rawTier);
        var isAuthenticated = user?.Identity?.IsAuthenticated == true || userId != "anonymous";

        return new SubscriptionSnapshot(
            userId,
            isAuthenticated,
            email,
            displayName,
            tier,
            BuildFeatures(tier),
            BuildLimits(tier));
    }

    public bool HasFeature(SubscriptionFeature feature)
    {
        var snapshot = GetCurrent();
        return feature switch
        {
            SubscriptionFeature.Coverage13 => snapshot.Features.CanUseCoverage13,
            SubscriptionFeature.Coverage14 => snapshot.Features.CanUseCoverage14,
            SubscriptionFeature.Export => snapshot.Features.CanExport,
            SubscriptionFeature.Backtest => snapshot.Features.CanRunBacktest,
            SubscriptionFeature.AuditReports => snapshot.Features.CanViewAuditReports,
            SubscriptionFeature.Api => snapshot.Features.CanUseApi,
            SubscriptionFeature.Portfolio => snapshot.Features.CanUseCoverage13,
            _ => false
        };
    }

    public SubscriptionMeResponseDto ToDto()
    {
        var snapshot = GetCurrent();
        return new SubscriptionMeResponseDto(
            snapshot.UserId,
            snapshot.IsAuthenticated,
            snapshot.Email,
            snapshot.DisplayName,
            snapshot.Tier,
            snapshot.Features,
            snapshot.Limits,
            SportotoProMaxText.Disclaimer);
    }

    private static string? FindClaim(ClaimsPrincipal? user, params string[] names)
    {
        if (user == null)
        {
            return null;
        }

        foreach (var name in names)
        {
            var value = user.FindFirst(name)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    private static string? FindHeader(HttpContext? context, string name)
    {
        if (context?.Request.Headers.TryGetValue(name, out var values) == true)
        {
            return values.FirstOrDefault();
        }

        return null;
    }

    private static string? FindBearerToken(HttpContext? context)
    {
        if (context?.Request.Headers.TryGetValue("Authorization", out var values) != true)
        {
            return null;
        }

        var value = values.FirstOrDefault();
        return value != null && value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? value["Bearer ".Length..].Trim()
            : null;
    }

    private static string NormalizeTier(string tier)
    {
        return tier.Trim().ToLowerInvariant() switch
        {
            "pro" => "Pro",
            "premium" => "Premium",
            _ => "Free"
        };
    }

    private static SubscriptionFeatureFlagsDto BuildFeatures(string tier)
    {
        return tier switch
        {
            "Pro" => new SubscriptionFeatureFlagsDto(true, true, true, true, true, true),
            "Premium" => new SubscriptionFeatureFlagsDto(true, true, true, false, false, false),
            _ => new SubscriptionFeatureFlagsDto(false, false, false, false, false, false)
        };
    }

    private static SubscriptionLimitsDto BuildLimits(string tier)
    {
        return tier switch
        {
            "Pro" => new SubscriptionLimitsDto(50, 500, 500, 600),
            "Premium" => new SubscriptionLimitsDto(1, 100, 100, 120),
            _ => new SubscriptionLimitsDto(1, 25, 25, 30)
        };
    }
}

public enum SubscriptionFeature
{
    Coverage13,
    Coverage14,
    Export,
    Backtest,
    AuditReports,
    Api,
    Portfolio
}

public sealed record SubscriptionSnapshot(
    string UserId,
    bool IsAuthenticated,
    string? Email,
    string? DisplayName,
    string Tier,
    SubscriptionFeatureFlagsDto Features,
    SubscriptionLimitsDto Limits);

public static class SportotoProMaxText
{
    public const string Disclaimer =
        "SportotoProMax yalnizca veri analizi ve karar destek amaciyla bilgi sunar. Sonuc veya kazanc garantisi vermez; nihai karar ve sorumluluk kullaniciya aittir.";
}
