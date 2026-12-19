using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application.Abstractions;
using TalentMatch.Application.Accounts;
using TalentMatch.Application.Candidates;
using TalentMatch.Domain;

namespace TalentMatch.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = Policies.ManageUsers)]
public class UsersController(UserService service, IUserRepository users, IWebHostEnvironment env) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(new
    {
        users = (await users.ListAsync(ct)).Select(UserView.From),
        demoAvailable = env.IsDevelopment(),
    });

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest r, CancellationToken ct) =>
        Ok(await service.CreateAsync(r.Name, r.Email, r.Roles, r.Password, ct));

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, [FromBody] UpdateUserRequest r, CancellationToken ct) =>
        await service.UpdateAsync(id, r.Name, r.Email, r.Roles, r.IsActive, ct) ? NoContent() : NotFound();

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct) =>
        await service.DeleteAsync(id, ct) ? NoContent() : NotFound();

    [HttpPut("{id}/password")]
    public async Task<IActionResult> ResetPassword(string id, [FromBody] ResetPasswordRequest r, CancellationToken ct) =>
        await service.ResetPasswordAsync(id, r.Password, ct) ? NoContent() : NotFound();

    // For trying out each role on a developer's machine.
    [HttpPost("demo")]
    public async Task<IActionResult> CreateDemoUsers(CancellationToken ct) =>
        env.IsDevelopment() ? Ok(await service.CreateDemoUsersAsync(ct)) : NotFound();

    [HttpPost("demo/referrals")]
    public async Task<IActionResult> CreateDemoReferrals([FromServices] DemoReferralService demo, CancellationToken ct) =>
        env.IsDevelopment() ? Ok(new { added = await demo.AddAsync(ct) }) : NotFound();
}
