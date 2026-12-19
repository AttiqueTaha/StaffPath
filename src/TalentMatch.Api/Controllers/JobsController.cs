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
public class JobsController(JobService service, RankingService ranking, HiringService hiring, IJobRepository jobs) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await jobs.ListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateJobRequest request, CancellationToken ct) =>
        Ok(await service.CreateAsync(request.Title, request.Description, request.CategoryId, ct));

    [Authorize(Policy = Policies.ManageHiring)]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct) =>
        await jobs.DeleteAsync(id, ct) ? NoContent() : NotFound();

    [HttpPut("{id}/requirements")]
    public async Task<IActionResult> UpdateRequirements(string id, [FromBody] UpdateRequirementsRequest request, CancellationToken ct) =>
        await service.UpdateRequirementsAsync(id, request.Requirements, ct) is { } job ? Ok(job) : NotFound();

    [HttpPut("{id}/category")]
    public async Task<IActionResult> SetCategory(string id, [FromBody] JobCategoryRequest request, CancellationToken ct) =>
        await jobs.SetCategoryAsync(id, request.CategoryId, ct) ? NoContent() : NotFound();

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
