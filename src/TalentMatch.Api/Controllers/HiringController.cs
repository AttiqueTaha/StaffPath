using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application;
using TalentMatch.Application.Abstractions;
using TalentMatch.Application.Hiring;

namespace TalentMatch.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Policy = Policies.Recruit)]
public class HiringController(HiringService hiring, IHiringRepository records, IUserRepository users) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard(CancellationToken ct) => Ok(await records.GetDashboardAsync(DateTime.Now, ct));

    // Everyone who can be asked to interview. Names only.
    [HttpGet("interviewers")]
    public async Task<IActionResult> ListInterviewers(CancellationToken ct) =>
        Ok((await users.ListAsync(ct)).Where(u => u.IsActive).Select(u => new { u.Id, u.Name }));

    [HttpPut("interviews/{id}")]
    public async Task<IActionResult> UpdateInterview(string id, [FromBody] InterviewDetails request, CancellationToken ct) =>
        await hiring.UpdateInterviewAsync(id, request, ct) ? NoContent() : NotFound();

    [HttpDelete("interviews/{id}")]
    public async Task<IActionResult> DeleteInterview(string id, CancellationToken ct) =>
        await records.DeleteInterviewAsync(id, ct) ? NoContent() : NotFound();

    [HttpDelete("notes/{id}")]
    public async Task<IActionResult> DeleteNote(string id, CancellationToken ct) =>
        await hiring.DeleteNoteAsync(id, ct) ? NoContent() : NotFound();
}
