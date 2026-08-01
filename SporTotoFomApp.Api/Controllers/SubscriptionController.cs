using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Data;
using SporTotoFomApp.Api.Models;
using SporTotoFomApp.Api.Services;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/subscription")]
public sealed class SubscriptionController : ControllerBase
{
    private readonly SubscriptionAccessService _subscriptionAccessService;
    private readonly UserAccountRepository _userAccountRepository;
    private readonly AuthTokenService _authTokenService;

    public SubscriptionController(
        SubscriptionAccessService subscriptionAccessService,
        UserAccountRepository userAccountRepository,
        AuthTokenService authTokenService)
    {
        _subscriptionAccessService = subscriptionAccessService;
        _userAccountRepository = userAccountRepository;
        _authTokenService = authTokenService;
    }

    [HttpGet("me")]
    public ActionResult<SubscriptionMeResponseDto> GetMe()
    {
        return Ok(_subscriptionAccessService.ToDto());
    }

    [HttpPost("select")]
    public async Task<ActionResult<AuthResponseDto>> SelectPlan(
        SubscriptionChangeRequestDto request,
        CancellationToken cancellationToken)
    {
        var current = _subscriptionAccessService.GetCurrent();
        if (!current.IsAuthenticated || !int.TryParse(current.UserId, out var userId))
        {
            return Unauthorized(new { message = "Abonelik planini degistirmek icin giris yapilmalidir." });
        }

        var tier = UserAccountRepository.NormalizeTier(request.Tier);
        var user = await _userAccountRepository.SetSubscriptionTierAsync(userId, tier, cancellationToken);
        if (user == null)
        {
            return NotFound(new { message = "Kullanici bulunamadi." });
        }

        var token = _authTokenService.CreateToken(user);
        return Ok(new AuthResponseDto(
            token,
            new SubscriptionMeResponseDto(
                user.Id.ToString(),
                true,
                user.Email,
                user.DisplayName,
                user.Tier,
                BuildFeatures(user.Tier),
                BuildLimits(user.Tier),
                SportotoProMaxText.Disclaimer)));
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
