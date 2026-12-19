using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TalentMatch.Application.Abstractions;
using TalentMatch.Application.Accounts;

namespace TalentMatch.Api.Controllers;

public record SetupRequest(string Name, string Email, string Password);
public record LoginRequest(string Email, string Password);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService auth, IUserRepository users) : ControllerBase
{
    private const string RefreshCookie = "talentmatch_refresh";

    [AllowAnonymous]
    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct) => Ok(new { needsSetup = !await users.AnyAsync(ct) });

    [AllowAnonymous]
    [EnableRateLimiting(Policies.LoginLimit)]
    [HttpPost("setup")]
    public async Task<IActionResult> Setup([FromBody] SetupRequest r, CancellationToken ct) =>
        SignedIn(await auth.SetupAsync(r.Name, r.Email, r.Password, ct));

    [AllowAnonymous]
    [EnableRateLimiting(Policies.LoginLimit)]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest r, CancellationToken ct) =>
        SignedIn(await auth.LoginAsync(r.Email, r.Password, ct));

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(CancellationToken ct) =>
        SignedIn(await auth.RefreshAsync(Request.Cookies[RefreshCookie], ct));

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(Request.Cookies[RefreshCookie], ct);
        Response.Cookies.Delete(RefreshCookie, CookieOptions());
        return NoContent();
    }

    [Authorize(Policy = Policies.AnySession)]
    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest r, [FromServices] ICurrentUser user, CancellationToken ct) =>
        SignedIn(await auth.ChangePasswordAsync(user.Id, r.CurrentPassword, r.NewPassword, ct));

    // The page keeps the JWT in memory only. The refresh token goes in a cookie that scripts
    // can't read and other sites can't send.
    private OkObjectResult SignedIn((Session Session, string RefreshToken) result)
    {
        var options = CookieOptions();
        options.MaxAge = AuthService.RefreshLifetime;
        Response.Cookies.Append(RefreshCookie, result.RefreshToken, options);
        return Ok(result.Session);
    }

    private CookieOptions CookieOptions() => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        Secure = Request.IsHttps,
        Path = "/api/auth",
    };
}
