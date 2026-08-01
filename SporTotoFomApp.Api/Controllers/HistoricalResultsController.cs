using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Models;
using SporTotoFomApp.Api.Services;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/historical-results")]
public sealed class HistoricalResultsController : ControllerBase
{
    private readonly HistoricalResultsUpdateService _historicalResultsUpdateService;
    private readonly ILogger<HistoricalResultsController> _logger;

    public HistoricalResultsController(
        HistoricalResultsUpdateService historicalResultsUpdateService,
        ILogger<HistoricalResultsController> logger)
    {
        _historicalResultsUpdateService = historicalResultsUpdateService;
        _logger = logger;
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<HistoricalRefreshDto>> Refresh(CancellationToken cancellationToken)
    {
        try
        {
            var result = await _historicalResultsUpdateService.RefreshAsync(AppContext.BaseDirectory, cancellationToken);
            return Ok(result.ToDto());
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Historical results refresh failed.");
            return Problem("Gecmis sonuclar guncellenemedi.");
        }
    }
}
