using Microsoft.AspNetCore.Mvc;
using SporTotoFomApp.Api.Models;

namespace SporTotoFomApp.Api.Controllers;

[ApiController]
[Route("api/experiments")]
public sealed class ExperimentsController : ControllerBase
{
    [HttpPost("start")]
    public ActionResult<ExperimentStartResponseDto> Start([FromBody] ExperimentStartRequestDto? request)
    {
        var normalized = request ?? new ExperimentStartRequestDto(null, null, null);
        return Accepted(new ExperimentStartResponseDto(
            "pending",
            "Deney modu API kontrati hazir. Calistirma servisi sonraki adimda baglanacak.",
            normalized));
    }
}
