using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application.Abstractions;
using TalentMatch.Application.Candidates;
using TalentMatch.Application.Jobs;

namespace TalentMatch.Api.Controllers;

// Resumes are added one per request so the UI can show progress.
[ApiController]
[Route("api/samples")]
[Authorize(Policy = Policies.Recruit)]
public class SamplesController(
    CandidateIngestionService ingestion, ApplicantService applicants, ISampleLibrary samples) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        await samples.GetAsync(ct) is { } set ? Ok(set) : NotFound("The samples folder is missing.");

    [HttpPost("{name}")]
    public async Task<IActionResult> Add(string name, [FromQuery] string? jobId, CancellationToken ct)
    {
        await using var stream = samples.OpenResume(name);
        if (stream is null) return NotFound();

        var added = jobId is null
            ? await ingestion.IngestAsync(name, stream, application: null, ct)
            : await applicants.UploadAsync(jobId, name, stream, ct);
        return added is null ? NotFound() : Ok(added);
    }
}
