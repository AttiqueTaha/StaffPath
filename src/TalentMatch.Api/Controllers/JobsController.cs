using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application;
using TalentMatch.Application.Abstractions;
using TalentMatch.Application.Hiring;
using TalentMatch.Application.Jobs;

namespace TalentMatch.Api.Controllers;

[ApiController]
[Route("api/jobs")]
[Authorize(Policy = Policies.Recruit)]
public class JobsController(
    JobService service, ApplicantService applicants, RankingService ranking, HiringService hiring, IJobRepository jobs) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await service.ListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateJobRequest request, CancellationToken ct) =>
        Ok(await service.CreateAsync(request.Details, request.AsDraft, ct));

    // The budget is part of the form: leaving it out removes it.
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, [FromBody] JobDetails request, CancellationToken ct) =>
        await service.UpdateAsync(id, request, ct) is { } job ? Ok(job) : NotFound();

    [Authorize(Policy = Policies.ManageHiring)]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct) =>
        await jobs.DeleteAsync(id, ct) ? NoContent() : NotFound();

    [HttpPut("{id}/status")]
    public async Task<IActionResult> SetStatus(string id, [FromBody] JobStatusRequest request, CancellationToken ct) =>
        await service.SetStatusAsync(id, request.Status, ct) ? NoContent() : NotFound();

    // The only place a budget leaves the API. An empty answer means none is set.
    [Authorize(Policy = Policies.SeeBudgets)]
    [HttpGet("{id}/budget")]
    public async Task<IActionResult> GetBudget(string id, [FromServices] IJobBudgetRepository budgets, CancellationToken ct) =>
        await budgets.GetAsync(id, ct) is { } budget ? Ok(budget) : NoContent();

    [HttpGet("{id}/history")]
    public async Task<IActionResult> GetHistory(string id, CancellationToken ct) => Ok(await jobs.ListEventsAsync(id, ct));

    // Adds a resume to the library and to this job.
    [HttpPost("{id}/resumes")]
    [RequestSizeLimit(CandidatesController.MaxUploadBytes)]
    public async Task<IActionResult> Upload(string id, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await applicants.UploadAsync(id, CandidatesController.PdfName(file), stream, ct) is { } candidate ? Ok(candidate) : NotFound();
    }

    [HttpPost("{id}/applicants")]
    public async Task<IActionResult> AddApplicants(string id, [FromBody] IdsRequest request, CancellationToken ct) =>
        await applicants.AddFromLibraryAsync(id, request.Ids, ct) is { } added ? Ok(new { added }) : NotFound();

    [HttpPost("{id}/applicants/remove")]
    public async Task<IActionResult> RemoveApplicants(string id, [FromBody] IdsRequest request, CancellationToken ct) =>
        Ok(new { removed = await applicants.RemoveAsync(id, request.Ids, ct) });

    [HttpPut("{id}/ranked-groups")]
    public async Task<IActionResult> SetRankedGroups(string id, [FromBody] RankedGroupsRequest request, CancellationToken ct) =>
        await service.SetRankedGroupsAsync(id, request.Groups, request.LibraryCategoryIds, ct) ? NoContent() : NotFound();

    [HttpPut("{id}/requirements")]
    public async Task<IActionResult> UpdateRequirements(string id, [FromBody] UpdateRequirementsRequest request, CancellationToken ct) =>
        await service.UpdateRequirementsAsync(id, request.Requirements, ct) is { } job ? Ok(job) : NotFound();

    // Reads the checklist again from the description, which clears the job's saved checks.
    [HttpPost("{id}/requirements/rebuild")]
    public async Task<IActionResult> RebuildRequirements(string id, CancellationToken ct) =>
        await service.RebuildRequirementsAsync(id, ct) is { } job ? Ok(job) : NotFound();

    // Saved results only, no AI calls.
    [HttpGet("{id}/ranking")]
    public async Task<IActionResult> GetRanking(string id, [FromQuery] int topN = 5, CancellationToken ct = default) =>
        await jobs.GetAsync(id, ct) is { } job ? Ok(await ranking.GetSavedAsync(job, topN, ct)) : NotFound();

    // Checks any promising resumes that haven't been checked yet, then ranks.
    [HttpPost("{id}/ranking")]
    public async Task<IActionResult> Rank(string id, [FromBody] RankRequest request, CancellationToken ct) =>
        await jobs.GetAsync(id, ct) is { } job ? Ok(await ranking.RankAsync(job, request.TopN, ct)) : NotFound();

    [HttpPut("{id}/stage")]
    public async Task<IActionResult> SetStage(string id, [FromBody] SetStageRequest request, CancellationToken ct)
    {
        await hiring.SetStageAsync(id, request.Ids, request.Stage, request.Reason, ct);
        return NoContent();
    }

    [HttpPost("{id}/interviews")]
    public async Task<IActionResult> AddInterview(string id, [FromBody] InterviewDetails request, CancellationToken ct) =>
        await hiring.AddInterviewAsync(id, request, ct) ? NoContent() : NotFound();
}
