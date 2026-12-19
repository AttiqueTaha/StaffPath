using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application;
using TalentMatch.Application.Assistant;

namespace TalentMatch.Api.Controllers;

[ApiController]
[Route("api/chat")]
[Authorize(Policy = Policies.Recruit)]
public class ChatController(RecruitingAssistant assistant) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Ask([FromBody] ChatRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Question)) throw new RejectedException("Type a question first.");
        if (request.Question.Length > 2000) throw new RejectedException("Keep questions under 2,000 characters.");

        return Ok(await assistant.AskAsync(request, ct));
    }
}
