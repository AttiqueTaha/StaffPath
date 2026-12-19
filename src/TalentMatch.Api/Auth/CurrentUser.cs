using System.Security.Claims;
using TalentMatch.Application.Abstractions;
using TalentMatch.Domain;

namespace TalentMatch.Api;

public class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal User => accessor.HttpContext?.User ?? throw new InvalidOperationException("There is no request.");

    public string Id => User.FindFirstValue("sub") ?? throw new InvalidOperationException("Nobody is signed in.");
    public IReadOnlyList<Role> Roles => RolesOf(User);

    public static IReadOnlyList<Role> RolesOf(ClaimsPrincipal user) =>
        user.FindAll("role").Select(c => Enum.TryParse<Role>(c.Value, out var role) ? role : Role.Employee).ToList();
}
