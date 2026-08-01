using DocGen.Core.DTOs;
using DocGen.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace DocGen.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class DocumentsController(IDocumentService service) : ControllerBase
{
    private Guid UserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpPost("generate")]
    [Consumes("application/json")]
    public async Task<IActionResult> Generate([FromBody] GenerateDocumentRequest request)
    {
        if (request.OutputFormat is not ("DOCX" or "PDF" or "DOC"))
            return BadRequest(new { error = "OutputFormat must be DOCX, DOC, or PDF." });

        var result = await service.GenerateAsync(request, UserId);

        return Ok(new
        {
            result.DocumentId,
            result.FileName,
            result.ContentType,
            Content = Convert.ToBase64String(result.Content),
            result.Success,
            result.ErrorMessage
        });
    }

    [HttpGet("history")]
    public async Task<IActionResult> GetHistory(
        [FromQuery] Guid? templateId,
        [FromQuery] int limit = 50)
    {
        var history = await service.GetHistoryAsync(UserId, templateId, limit);
        return Ok(history);
    }
}
