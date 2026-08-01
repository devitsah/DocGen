using DocGen.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace DocGen.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class TemplatesController(ITemplateService service) : ControllerBase
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024;

    private static readonly string[] AllowedMimeTypes =
    [
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/msword"
    ];

    private static readonly string[] AllowedExtensions = [".docx", ".doc"];

    private Guid UserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> GetAll() =>
        Ok(await service.GetAllAsync(UserId));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var t = await service.GetByIdAsync(id, UserId);
        return t is null ? NotFound() : Ok(t);
    }

    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Upload(
        IFormFile file,
        [FromForm] string name,
        [FromForm] string? description)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "No file uploaded." });

        if (file.Length > MaxFileSizeBytes)
            return BadRequest(new { error = "File exceeds the 10 MB size limit." });

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            return BadRequest(new { error = "Only .docx and .doc files are supported." });

        if (!AllowedMimeTypes.Contains(file.ContentType))
            return BadRequest(new { error = "Invalid file type. Upload a Word document (.docx or .doc)." });

        if (string.IsNullOrWhiteSpace(name))
            return BadRequest(new { error = "Template name is required." });

        await using var stream = file.OpenReadStream();
        var dto = await service.UploadAsync(
            stream, file.FileName, file.ContentType, name, description, UserId);

        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await service.DeleteAsync(id, UserId);
        return NoContent();
    }
}
