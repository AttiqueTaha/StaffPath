using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application;
using TalentMatch.Application.Abstractions;
using TalentMatch.Application.Candidates;
using TalentMatch.Application.Hiring;

namespace TalentMatch.Api.Controllers;

[ApiController]
[Route("api/candidates")]
[Authorize(Policy = Policies.Recruit)]
public class CandidatesController(
    CandidateIngestionService ingestion, CategorizationService categorization, HiringService hiring,
    ICandidateRepository candidates, IHiringRepository records) : ControllerBase
{
    public const int MaxUploadBytes = 10_000_000;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await candidates.ListAsync(ct));

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken ct) =>
        await candidates.GetAsync(id, ct) is { } candidate ? Ok(candidate) : NotFound();

    [HttpPost]
    [RequestSizeLimit(MaxUploadBytes)]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await ingestion.IngestAsync(PdfName(file), stream, application: null, ct));
    }

    public static string PdfName(IFormFile file)
    {
        var name = Path.GetFileName(file.FileName);
        return name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
            ? name : throw new RejectedException($"{name} isn't a PDF. Only PDF resumes are supported.");
    }

    [Authorize(Policy = Policies.ManageHiring)]
    [HttpPost("delete")]
    public async Task<IActionResult> Delete([FromBody] IdsRequest request, CancellationToken ct)
    {
        await candidates.DeleteAsync(request.Ids, ct);
        return NoContent();
    }

    [HttpPut("category")]
    public async Task<IActionResult> SetCategory([FromBody] SetCategoryRequest request, CancellationToken ct)
    {
        await candidates.SetCategoryAsync(request.Ids, request.CategoryId, ct);
        return NoContent();
    }

    [HttpPut("active")]
    public async Task<IActionResult> SetActive([FromBody] SetActiveRequest request, CancellationToken ct)
    {
        await candidates.SetActiveAsync(request.Ids, request.Active, ct);
        return NoContent();
    }

    [HttpPut("seniority")]
    public async Task<IActionResult> SetSeniority([FromBody] SetSeniorityRequest request, CancellationToken ct)
    {
        await candidates.SetSeniorityAsync(request.Ids, request.Seniority, ct);
        return NoContent();
    }

    // The AI suggests a category and a seniority for a few people at a time.
    [HttpPost("categorize")]
    public async Task<IActionResult> Categorize([FromBody] IdsRequest request, CancellationToken ct) =>
        Ok(new { categorized = await categorization.SortAsync(request.Ids, ct) });

    [HttpPost("{id}/duplicate")]
    public async Task<IActionResult> ResolveDuplicate(string id, [FromBody] ResolveDuplicateRequest request, CancellationToken ct) =>
        await candidates.ResolveDuplicateAsync(id, request.Keep, ct) ? NoContent() : NotFound();

    [HttpGet("{id}/record")]
    public async Task<IActionResult> GetRecord(string id, CancellationToken ct) => Ok(await records.GetRecordAsync(id, ct));

    [HttpPost("{id}/notes")]
    public async Task<IActionResult> AddNote(string id, [FromBody] NoteRequest request, CancellationToken ct) =>
        await hiring.AddNoteAsync(id, request.Text, ct) ? NoContent() : NotFound();
}
