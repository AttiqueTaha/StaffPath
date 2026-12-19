using TalentMatch.Domain;

namespace TalentMatch.Api;

public record UpdateUserRequest(string Name, List<Role> Roles, bool IsActive);
