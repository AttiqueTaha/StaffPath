using System.Security.Claims;
using TalentMatch.Application.Abstractions;
using TalentMatch.Domain;

namespace TalentMatch.Api;

public class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal User => accessor.HttpContext?.User ?? throw new InvalidOperationException("There is no request.");

    public string Id => User.FindFirstValue("sub") ?? throw new InvalidOperationException("Nobody is signed in.");
    public Role Role => RoleOf(User);

    public static Role RoleOf(ClaimsPrincipal user) => Enum.TryParse<Role>(user.FindFirstValue("role"), out var role) ? role : Role.Employee;
}
