using Microsoft.AspNetCore.Mvc;
using TalentMatch.Api.Models;
using TalentMatch.Api.Services;

namespace TalentMatch.Api.Controllers;

[ApiController]
[Route("api/chat")]
public class ChatController(RecruitingAssistant assistant) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Ask([FromBody] ChatRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Question)) return BadRequest("Type a question first.");
        if (request.Question.Length > 2000) return BadRequest("Keep questions under 2,000 characters.");

        return Ok(await assistant.AskAsync(request, ct));
    }
}
