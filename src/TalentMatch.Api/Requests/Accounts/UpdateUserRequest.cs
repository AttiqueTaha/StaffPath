using TalentMatch.Domain;

namespace TalentMatch.Api;

public record UpdateUserRequest(string Name, string Email, List<Role> Roles, bool IsActive);
