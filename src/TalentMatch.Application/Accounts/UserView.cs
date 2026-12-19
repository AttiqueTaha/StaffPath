namespace TalentMatch.Application.Accounts;

public record UserView(string Id, string Name, string Email, IReadOnlyList<Role> Roles, bool IsActive, bool MustChangePassword)
{
    public static UserView From(User u) => new(u.Id, u.Name, u.Email, u.Roles, u.IsActive, u.MustChangePassword);
}
