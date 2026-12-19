using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application.Abstractions;
using TalentMatch.Application.Candidates;

namespace TalentMatch.Api.Controllers;

// Resumes are added one per request so the UI can show progress.
[ApiController]
[Route("api/samples")]
[Authorize(Policy = Policies.Recruit)]
public class SamplesController(CandidateIngestionService ingestion, ISampleLibrary samples) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        await samples.GetAsync(ct) is { } set ? Ok(set) : NotFound("The samples folder is missing.");

    [HttpPost("{name}")]
    public async Task<IActionResult> Add(string name, CancellationToken ct)
    {
        await using var stream = samples.OpenResume(name);
        return stream is null ? NotFound() : Ok(await ingestion.IngestAsync(name, stream, referrerId: null, ct));
    }
}
