using Microsoft.AspNetCore.Mvc;
using TalentMatch.Api.Models;
using TalentMatch.Api.Services;

namespace TalentMatch.Api.Controllers;

[ApiController]
[Route("api/jobs")]
public class JobsController(JobService service, JobStore store, RankingService ranking) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await store.ListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateJobRequest request, CancellationToken ct)
    {
        var title = request.Title.Trim();
        var description = request.Description.Trim();
        if (title == "") return BadRequest("Give the job a title.");
        if (title.Length > 120) return BadRequest("Keep the title under 120 characters.");
        if (description.Length < 40) return BadRequest("Paste a fuller job description, at least a sentence or two.");
        if (description.Length > 20_000) return BadRequest("Keep the job description under 20,000 characters.");

        return Ok(await service.CreateAsync(title, description, ct));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct) =>
        await store.DeleteAsync(id, ct) ? NoContent() : NotFound();

    // Changes priorities or drops requirements. New or reworded ones are ignored, because saved
    // checks wouldn't cover them. Scores are computed on read, so no AI calls follow.
    [HttpPut("{id}/requirements")]
    public async Task<IActionResult> UpdateRequirements(string id, [FromBody] UpdateRequirementsRequest request, CancellationToken ct)
    {
        if (await store.GetAsync(id, ct) is not { } job) return NotFound();

        var updated = job.Requirements
            .Select(r => request.Requirements.FirstOrDefault(u => u.Id == r.Id) is { } u ? r with { Priority = u.Priority } : null)
            .OfType<Requirement>()
            .OrderBy(r => r.Priority).ThenBy(r => int.Parse(r.Id[1..]))
            .ToList();
        if (updated.Count == 0) return BadRequest("Keep at least one requirement.");

        await store.UpdateRequirementsAsync(id, updated, ct);
        return Ok(job with { Requirements = updated });
    }

    // Saved results only, no AI calls.
    [HttpGet("{id}/ranking")]
    public async Task<IActionResult> GetRanking(string id, [FromQuery] int topN = 5, CancellationToken ct = default) =>
        await store.GetAsync(id, ct) is { } job ? Ok(await ranking.GetSavedAsync(job, topN, ct)) : NotFound();

    // Checks any promising resumes that haven't been checked yet, then ranks.
    [HttpPost("{id}/ranking")]
    public async Task<IActionResult> Rank(string id, [FromBody] RankRequest request, CancellationToken ct) =>
        await store.GetAsync(id, ct) is { } job ? Ok(await ranking.RankAsync(job, request.TopN, ct)) : NotFound();

    [HttpPut("{id}/shortlist/{candidateId}")]
    public async Task<IActionResult> AddToShortlist(string id, string candidateId, CancellationToken ct)
    {
        await store.AddToShortlistAsync(id, candidateId, ct);
        return NoContent();
    }

    [HttpDelete("{id}/shortlist/{candidateId}")]
    public async Task<IActionResult> RemoveFromShortlist(string id, string candidateId, CancellationToken ct)
    {
        await store.RemoveFromShortlistAsync(id, candidateId, ct);
        return NoContent();
    }
}
