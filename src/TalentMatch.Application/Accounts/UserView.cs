namespace TalentMatch.Application.Accounts;

public record UserView(string Id, string Name, string Email, Role Role, bool IsActive, bool MustChangePassword)
{
    public static UserView From(User u) => new(u.Id, u.Name, u.Email, u.Role, u.IsActive, u.MustChangePassword);
}
