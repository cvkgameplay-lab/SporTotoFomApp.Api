using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Data;
using SporTotoFomApp.Api.Models;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/experiment")]
public sealed class ExperimentController : ControllerBase
{
    private readonly AutopsyRepository _repository;
    private readonly ILogger<ExperimentController> _logger;

    public ExperimentController(
        AutopsyRepository repository,
        ILogger<ExperimentController> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    [HttpGet("recommended-strategies")]
    public async Task<ActionResult<RecommendedStrategiesResponseDto>> GetRecommendedStrategies(
        [FromQuery] int limit = 20,
        [FromQuery] int maxColumnCount = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _repository.GetRecommendedStrategiesAsync(
                limit,
                maxColumnCount,
                cancellationToken));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Recommended experiment strategies could not be loaded.");
            return Problem("Deney modu strateji onerileri okunamadi.");
        }
    }
}
