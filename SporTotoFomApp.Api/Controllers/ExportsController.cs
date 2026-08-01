using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Models;
using SporTotoFomApp.Api.Services;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/exports")]
public sealed class ExportsController : ControllerBase
{
    private readonly CouponExportService _couponExportService;
    private readonly SubscriptionAccessService _subscriptionAccessService;
    private readonly ILogger<ExportsController> _logger;

    public ExportsController(
        CouponExportService couponExportService,
        SubscriptionAccessService subscriptionAccessService,
        ILogger<ExportsController> logger)
    {
        _couponExportService = couponExportService;
        _subscriptionAccessService = subscriptionAccessService;
        _logger = logger;
    }

    [HttpPost("coupons")]
    public async Task<ActionResult<CouponExportResponseDto>> ExportCoupons(
        CouponExportRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!_subscriptionAccessService.HasFeature(SubscriptionFeature.Export))
            {
                return StatusCode(402, new
                {
                    message = "Kupon export islemi Premium veya Pro abonelik gerektirir.",
                    requiredTier = "Premium",
                    feature = SubscriptionFeature.Export.ToString()
                });
            }

            var subscription = _subscriptionAccessService.GetCurrent();
            return Ok(await _couponExportService.ExportAsync(request, subscription, cancellationToken));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Coupon export failed for round {RoundId}.", request.RoundId);
            return Problem("Kupon export ciktisi olusturulamadi.");
        }
    }
}
