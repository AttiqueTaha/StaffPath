namespace TalentMatch.Domain;

// The one place that says what each role may do.
public static class Permissions
{
    // Candidates, jobs, rankings, interviews and the assistant.
    public static bool CanRecruit(this Role role) => role is Role.Hr or Role.HrManager or Role.Admin;

    // Deleting data, managing categories, and anything about offers and hires.
    public static bool CanManageHiring(this Role role) => role is Role.HrManager or Role.Admin;

    public static bool CanManageUsers(this Role role) => role is Role.Admin;

    public static bool CanMove(this Role role, Stage from, Stage to) =>
        role.CanManageHiring() || (role.CanRecruit() && !IsManagerDecision(from) && !IsManagerDecision(to));

    private static bool IsManagerDecision(Stage stage) => stage is Stage.Offer or Stage.Hired;
}
