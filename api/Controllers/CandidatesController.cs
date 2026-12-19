using Microsoft.AspNetCore.Mvc;
using TalentMatch.Api.Models;
using TalentMatch.Api.Services;

namespace TalentMatch.Api.Controllers;

[ApiController]
[Route("api/candidates")]
public class CandidatesController(CandidateIngestionService ingestion, CandidateStore store) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await store.ListAsync(ct));

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken ct) =>
        await store.GetAsync(id, ct) is { } candidate ? Ok(candidate) : NotFound();

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct) =>
        await store.DeleteAsync(id, ct) ? NoContent() : NotFound();

    [HttpPost("{id}/duplicate")]
    public async Task<IActionResult> ResolveDuplicate(string id, [FromBody] ResolveDuplicateRequest request, CancellationToken ct) =>
        await store.ResolveDuplicateAsync(id, request.Keep, ct) ? NoContent() : NotFound();

    [HttpPost]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
    {
        var name = Path.GetFileName(file.FileName);
        if (!name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            return BadRequest($"{name} isn't a PDF. Only PDF resumes are supported.");

        await using var stream = file.OpenReadStream();
        try
        {
            return Ok(await ingestion.IngestAsync(name, stream, ct));
        }
        catch (ResumeRejectedException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}
