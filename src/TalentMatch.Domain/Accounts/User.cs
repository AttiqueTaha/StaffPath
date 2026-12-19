namespace TalentMatch.Domain;

// Accounts are deactivated, never deleted, so records keep the names of the people behind them.
// SessionVersion changes whenever existing sign-ins must stop working.
public record User(
    string Id, string Name, string Email, Role Role, bool IsActive, bool MustChangePassword,
    string PasswordHash, string SessionVersion, DateTime CreatedAt);
