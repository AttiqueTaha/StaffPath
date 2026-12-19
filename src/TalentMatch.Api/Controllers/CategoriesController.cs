using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application.Abstractions;
using TalentMatch.Application.Candidates;

namespace TalentMatch.Api.Controllers;

[ApiController]
[Route("api/categories")]
[Authorize(Policy = Policies.Recruit)]
public class CategoriesController(CategoryService service, ICategoryRepository categories) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await categories.ListAsync(ct));

    [Authorize(Policy = Policies.ManageHiring)]
    [HttpPost]
    public async Task<IActionResult> Add([FromBody] NameRequest request, CancellationToken ct) =>
        Ok(await service.AddAsync(request.Name, ct));

    [Authorize(Policy = Policies.ManageHiring)]
    [HttpPut("{id}")]
    public async Task<IActionResult> Rename(string id, [FromBody] NameRequest request, CancellationToken ct)
    {
        await service.RenameAsync(id, request.Name, ct);
        return NoContent();
    }

    [Authorize(Policy = Policies.ManageHiring)]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct) =>
        await categories.DeleteAsync(id, ct) ? NoContent() : NotFound();
}
