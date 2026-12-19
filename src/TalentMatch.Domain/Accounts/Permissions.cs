namespace TalentMatch.Domain;

// The one place that says what each role may do. People can hold several roles, and one that allows
// something is enough.
public static class Permissions
{
    // Candidates, jobs, rankings, interviews and the assistant.
    public static bool CanRecruit(this IReadOnlyCollection<Role> roles) =>
        roles.Contains(Role.Hr) || roles.CanManageHiring();

    // Deleting data, managing categories, and anything about offers and hires.
    public static bool CanManageHiring(this IReadOnlyCollection<Role> roles) =>
        roles.Contains(Role.HrManager) || roles.Contains(Role.Admin);

    // The most a job may pay. Separate from CanRecruit, so a role added later doesn't get it by accident.
    public static bool CanSeeBudgets(this IReadOnlyCollection<Role> roles) =>
        roles.Contains(Role.Hr) || roles.Contains(Role.HrManager) || roles.Contains(Role.Admin);

    public static bool CanManageUsers(this IReadOnlyCollection<Role> roles) => roles.Contains(Role.Admin);

    public static bool CanMove(this IReadOnlyCollection<Role> roles, Stage from, Stage to) =>
        roles.CanManageHiring() || (roles.CanRecruit() && !IsManagerDecision(from) && !IsManagerDecision(to));

    private static bool IsManagerDecision(Stage stage) => stage is Stage.Offer or Stage.Hired;
}
