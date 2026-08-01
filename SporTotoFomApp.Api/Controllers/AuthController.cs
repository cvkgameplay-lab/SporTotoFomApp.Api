using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Data;
using SporTotoFomApp.Api.Models;
using SporTotoFomApp.Api.Services;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly UserAccountRepository _userAccountRepository;
    private readonly PasswordHashService _passwordHashService;
    private readonly AuthTokenService _authTokenService;
    private readonly SubscriptionAccessService _subscriptionAccessService;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        UserAccountRepository userAccountRepository,
        PasswordHashService passwordHashService,
        AuthTokenService authTokenService,
        SubscriptionAccessService subscriptionAccessService,
        ILogger<AuthController> logger)
    {
        _userAccountRepository = userAccountRepository;
        _passwordHashService = passwordHashService;
        _authTokenService = authTokenService;
        _subscriptionAccessService = subscriptionAccessService;
        _logger = logger;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponseDto>> Register(
        AuthRegisterRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var validation = ValidateRegisterRequest(request);
            if (validation != null)
            {
                return BadRequest(new { message = validation });
            }

            if (await _userAccountRepository.GetByEmailAsync(request.Email, cancellationToken) != null)
            {
                return Conflict(new { message = "Bu e-posta adresiyle kayitli kullanici zaten var." });
            }

            var passwordHash = _passwordHashService.CreateHash(request.Password);
            var user = await _userAccountRepository.CreateAsync(
                request.Email,
                request.DisplayName,
                passwordHash.Hash,
                passwordHash.Salt,
                request.IsAgeConfirmed,
                request.HasAcceptedTerms,
                cancellationToken);

            return Ok(ToAuthResponse(user));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "User registration failed for {Email}.", request.Email);
            return Problem("Kullanici kaydi tamamlanamadi.");
        }
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponseDto>> Login(
        AuthLoginRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var user = await _userAccountRepository.GetByEmailAsync(request.Email, cancellationToken);
            if (user == null ||
                !_passwordHashService.Verify(request.Password, user.PasswordHash, user.PasswordSalt))
            {
                return Unauthorized(new { message = "E-posta veya sifre hatali." });
            }

            return Ok(ToAuthResponse(user));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "User login failed for {Email}.", request.Email);
            return Problem("Kullanici girisi tamamlanamadi.");
        }
    }

    [HttpGet("me")]
    public ActionResult<SubscriptionMeResponseDto> Me()
    {
        return Ok(_subscriptionAccessService.ToDto());
    }

    private AuthResponseDto ToAuthResponse(UserAccount user)
    {
        var token = _authTokenService.CreateToken(user);
        return new AuthResponseDto(
            token,
            new SubscriptionMeResponseDto(
                user.Id.ToString(),
                true,
                user.Email,
                user.DisplayName,
                user.Tier,
                BuildFeatures(user.Tier),
                BuildLimits(user.Tier),
                SportotoProMaxText.Disclaimer));
    }

    private static string? ValidateRegisterRequest(AuthRegisterRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) ||
            !request.Email.Contains('@') ||
            request.Email.Length > 254)
        {
            return "Gecerli bir e-posta adresi girilmelidir.";
        }

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
        {
            return "Sifre en az 8 karakter olmalidir.";
        }

        if (!request.IsAgeConfirmed)
        {
            return "Kayit icin 18+ yas beyaninin onaylanmasi gerekir.";
        }

        return request.HasAcceptedTerms
            ? null
            : "Kayit icin kullanici sozlesmesi, platform sorumluluk metni ve KVKK aydinlatma onaylanmalidir.";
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
