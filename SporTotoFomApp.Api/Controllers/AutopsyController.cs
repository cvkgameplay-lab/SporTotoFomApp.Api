using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Data;
using SporTotoFomApp.Api.Models;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/autopsy")]
public sealed class AutopsyController : ControllerBase
{
    private readonly AutopsyRepository _repository;
    private readonly ILogger<AutopsyController> _logger;

    public AutopsyController(
        AutopsyRepository repository,
        ILogger<AutopsyController> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    [HttpGet("rounds")]
    public async Task<ActionResult<AutopsyRoundsResponseDto>> GetRounds(
        [FromQuery] int maxColumnCount = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _repository.GetRoundsAsync(maxColumnCount, cancellationToken));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Autopsy rounds could not be loaded.");
            return Problem("Otopsi haftalari okunamadi.");
        }
    }

    [HttpGet("summary")]
    public async Task<ActionResult<AutopsySummaryResponseDto>> GetSummary(
        [FromQuery] int maxColumnCount = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _repository.GetSummaryAsync(maxColumnCount, cancellationToken));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Autopsy summary could not be loaded.");
            return Problem("Otopsi ozeti okunamadi.");
        }
    }

    [HttpGet("rounds/{roundId:int}")]
    public async Task<ActionResult<AutopsyRoundDetailResponseDto>> GetRound(
        int roundId,
        [FromQuery] int maxColumnCount = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _repository.GetRoundDetailsAsync(roundId, maxColumnCount, cancellationToken));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Autopsy round {RoundId} could not be loaded.", roundId);
            return Problem("Secili hafta otopsi sonucu okunamadi.");
        }
    }

    [HttpGet("chart-data")]
    public async Task<ActionResult<AutopsyChartDataResponseDto>> GetChartData(
        [FromQuery] int? roundId,
        [FromQuery] int minCorrect = 0,
        [FromQuery] bool positiveRoiOnly = false,
        [FromQuery] bool exactOnly = false,
        [FromQuery] int maxColumnCount = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _repository.GetChartDataAsync(
                roundId,
                minCorrect,
                positiveRoiOnly,
                exactOnly,
                maxColumnCount,
                cancellationToken));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Autopsy chart data could not be loaded.");
            return Problem("Otopsi grafik verisi okunamadi.");
        }
    }

    [HttpGet("stability")]
    public async Task<ActionResult<AutopsyStabilityResponseDto>> GetStability(
        [FromQuery] int maxColumnCount = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _repository.GetStabilityAsync(maxColumnCount, cancellationToken));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Autopsy stability could not be loaded.");
            return Problem("Otopsi stabilite analizi okunamadi.");
        }
    }

    [HttpGet("seed-neighborhoods")]
    public async Task<ActionResult<AutopsySeedNeighborhoodsResponseDto>> GetSeedNeighborhoods(
        [FromQuery] int maxColumnCount = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _repository.GetSeedNeighborhoodsAsync(maxColumnCount, cancellationToken));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Autopsy seed neighborhoods could not be loaded.");
            return Problem("Seed cevresi analizi okunamadi.");
        }
    }

    [HttpGet("leave-one-round-out")]
    public async Task<ActionResult<AutopsyLeaveOneRoundOutResponseDto>> GetLeaveOneRoundOut(
        [FromQuery] int maxColumnCount = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _repository.GetLeaveOneRoundOutAsync(maxColumnCount, cancellationToken));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Autopsy leave-one-round-out could not be loaded.");
            return Problem("Leave-one-round-out analizi okunamadi.");
        }
    }
}
