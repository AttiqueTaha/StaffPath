using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application.Abstractions;
using TalentMatch.Application.Company;
using TalentMatch.Domain;

namespace TalentMatch.Api.Controllers;

// The lists a company manages itself: /api/lists/categories, /departments and /jobTypes.
[ApiController]
[Route("api/lists")]
[Authorize(Policy = Policies.Recruit)]
public class ListsController(ListService service, IListRepository lists) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> ListAll(CancellationToken ct) => Ok(new
    {
        categories = await lists.ListAsync(ListKind.Categories, ct),
        departments = await lists.ListAsync(ListKind.Departments, ct),
        jobTypes = await lists.ListAsync(ListKind.JobTypes, ct),
    });

    [HttpGet("{kind}/starters")]
    public IActionResult ListStarterNames(ListKind kind) => Ok(ListStarters.For(kind));

    [Authorize(Policy = Policies.ManageHiring)]
    [HttpPost("{kind}/starters")]
    public async Task<IActionResult> AddStarter(ListKind kind, [FromBody] NameRequest request, CancellationToken ct)
    {
        await service.AddStarterAsync(kind, request.Name, ct);
        return NoContent();
    }

    [Authorize(Policy = Policies.ManageHiring)]
    [HttpPost("{kind}")]
    public async Task<IActionResult> Add(ListKind kind, [FromBody] NameRequest request, CancellationToken ct) =>
        Ok(await service.AddAsync(kind, request.Name, ct));

    [Authorize(Policy = Policies.ManageHiring)]
    [HttpPut("{kind}/{id}")]
    public async Task<IActionResult> Rename(ListKind kind, string id, [FromBody] NameRequest request, CancellationToken ct)
    {
        await service.RenameAsync(kind, id, request.Name, ct);
        return NoContent();
    }

    [Authorize(Policy = Policies.ManageHiring)]
    [HttpPost("{kind}/{id}/merge")]
    public async Task<IActionResult> Merge(ListKind kind, string id, [FromBody] MergeRequest request, CancellationToken ct) =>
        await service.MergeAsync(kind, id, request.IntoId, ct) ? NoContent() : NotFound();

    [Authorize(Policy = Policies.ManageHiring)]
    [HttpDelete("{kind}/{id}")]
    public async Task<IActionResult> Delete(ListKind kind, string id, CancellationToken ct) =>
        await lists.DeleteAsync(kind, id, ct) ? NoContent() : NotFound();
}
