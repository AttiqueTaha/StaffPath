using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application.Hiring;

namespace TalentMatch.Api.Controllers;

// Open to every signed-in role.
[ApiController]
[Route("api/my")]
public class MyWorkController(MyWorkService service) : ControllerBase
{
    [HttpGet("interviews")]
    public async Task<IActionResult> ListInterviews(CancellationToken ct) => Ok(await service.ListInterviewsAsync(ct));

    [HttpGet("interviews/{id}")]
    public async Task<IActionResult> GetInterview(string id, CancellationToken ct) =>
        await service.GetInterviewAsync(id, ct) is { } interview ? Ok(interview) : NotFound();

    [HttpPut("interviews/{id}/feedback")]
    public async Task<IActionResult> GiveFeedback(string id, [FromBody] FeedbackRequest r, CancellationToken ct) =>
        await service.GiveFeedbackAsync(id, r.Feedback, r.Rating, ct) ? NoContent() : NotFound();

    [HttpGet("referrals")]
    public async Task<IActionResult> ListReferrals(CancellationToken ct) => Ok(await service.ListReferralsAsync(ct));

    // Open jobs, so they can choose one when referring someone.
    [HttpGet("jobs")]
    public async Task<IActionResult> ListOpenJobs(CancellationToken ct) => Ok(await service.ListOpenJobsAsync(ct));

    // Says only that it worked: the profile the AI wrote is for the hiring team.
    [HttpPost("referrals")]
    [RequestSizeLimit(CandidatesController.MaxUploadBytes)]
    public async Task<IActionResult> Refer(IFormFile file, [FromForm] string? jobId, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await service.ReferAsync(jobId, CandidatesController.PdfName(file), stream, ct) ? NoContent() : NotFound();
    }
}
