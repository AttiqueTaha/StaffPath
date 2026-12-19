namespace TalentMatch.Domain;

// Accounts are deactivated, never deleted, so records keep the names of the people behind them.
// A user can hold several roles and may do whatever any of them allows.
// SessionVersion changes whenever existing sign-ins must stop working.
public record User(
    string Id, string Name, string Email, IReadOnlyList<Role> Roles, bool IsActive, bool MustChangePassword,
    string PasswordHash, string SessionVersion, DateTime CreatedAt);
