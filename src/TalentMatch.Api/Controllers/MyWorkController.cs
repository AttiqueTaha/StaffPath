using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application.Hiring;

namespace TalentMatch.Api.Controllers;

public record FeedbackRequest(string Feedback, int Rating);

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

    // Says only that it worked: the profile the AI wrote is for the hiring team.
    [HttpPost("referrals")]
    [RequestSizeLimit(CandidatesController.MaxUploadBytes)]
    public async Task<IActionResult> Refer(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        await service.ReferAsync(CandidatesController.PdfName(file), stream, ct);
        return NoContent();
    }
}
