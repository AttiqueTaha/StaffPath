using Microsoft.AspNetCore.Authorization;

namespace TalentMatch.Api;

// Names for [Authorize(Policy = ...)]. What each role may do is decided in Domain's Permissions.
public static class Policies
{
    public const string Recruit = nameof(Recruit);
    public const string ManageHiring = nameof(ManageHiring);
    public const string SeeBudgets = nameof(SeeBudgets);
    public const string ManageUsers = nameof(ManageUsers);

    // Signed in, even if a temporary password still has to be changed.
    public const string AnySession = nameof(AnySession);
    public const string LoginLimit = nameof(LoginLimit);
}
